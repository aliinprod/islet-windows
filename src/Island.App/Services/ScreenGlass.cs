using System.Diagnostics;
using System.Runtime.InteropServices;
using Island.Core;

namespace Island.App.Services;

/// <summary>A piece of the desktop, blurred, that a window draws as its glass.</summary>
sealed class GlassPane(bool isWindow, int cell, int radius, int passes, double vivid)
{
    public readonly object Gate = new();
    internal readonly bool IsWindow = isWindow;
    internal readonly int Cell = cell, Radius = radius, Passes = passes;
    internal readonly double Vivid = vivid;
    internal byte[] Raw = [], Shown = [], Spare = [];
    internal long TintedAt;
    internal bool Needs = true;
    Box area, look;
    double scale = 1;
    bool isLive, isFast;

    public int Width { get; private set; }
    public int Height { get; private set; }
    public byte[] Pixels => Shown;
    public Tint Tint { get; internal set; } = new(false, new(40, 44, 60), .5, 1);
    public bool HasImage { get; internal set; }
    public Action? Ready;
    internal bool IsLive => isLive;
    internal bool IsFast => isFast;
    internal Box Area => area;
    internal Box Look => look;
    internal int Step => Math.Max(1, (int)Math.Round(Cell * scale));

    public void Place(Box where, double dpi)
    {
        lock (Gate)
        {
            if (where == area && dpi == scale) return;
            area = where; scale = dpi;
            int w = Math.Max(1, where.Width / Step), h = Math.Max(1, where.Height / Step);
            if (w != Width || h != Height) { Width = w; Height = h; Raw = new byte[w * h * 4]; Shown = new byte[w * h * 4]; Spare = new byte[w * h * 4]; HasImage = false; }
            Needs = true;
        }
    }

    public void LookAt(Box inside) { if (look == inside) return; look = inside; TintedAt = 0; Needs = true; }
    public void Live(bool on, bool fast) { if (on && !isLive) { Needs = true; TintedAt = 0; } isLive = on; isFast = fast; }
}

sealed unsafe class ScreenGlass : IDisposable
{
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(in Guid id, out nint factory);
    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(nint adapter, int type, nint sw, uint flags, nint levels, uint count, uint sdk, out nint device, nint level, out nint context);
    [StructLayout(LayoutKind.Sequential)] struct FrameInfo { public long Present, Mouse; public uint Accumulated; public int Coalesced, Masked, X, Y, Visible; public uint Meta, Shape; }
    [StructLayout(LayoutKind.Sequential)] struct Texture { public uint W, H, Mips, Array, Format, Samples, Quality, Usage, Bind, Cpu, Misc; }
    [StructLayout(LayoutKind.Sequential)] struct Part { public uint L, T, F, R, B, Back; }
    static nint Slot(nint o, int i) => (*(nint**)o)[i];
    static void Free(ref nint o) { if (o != 0) { Marshal.Release(o); o = 0; } }
    static readonly Guid Factory1 = new("770aae78-f26f-4dba-a829-253c83d1b387"), Output1 = new("00cddea8-939b-4b83-a340-a685226666cc"), Texture2D = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    sealed class Screen : IDisposable
    {
        public Box Bounds;
        public nint Device, Context, Duplication, Last, Staging;
        public int StagingW, StagingH;
        public bool HasFrame;
        public void Dispose() { Free(ref Staging); Free(ref Last); Free(ref Duplication); Free(ref Context); Free(ref Device); }
    }

    readonly List<GlassPane> panes = [];
    readonly List<Screen> screens = [];
    readonly AutoResetEvent wake = new(false);
    readonly Thread thread;
    volatile bool ended;

    public ScreenGlass() { thread = new(Work) { IsBackground = true, Name = "Glass", Priority = ThreadPriority.AboveNormal }; thread.Start(); }
    public GlassPane Add(GlassPane pane) { lock (panes) panes.Add(pane); return pane; }
    public void Remove(GlassPane pane) { lock (panes) panes.Remove(pane); }
    public void Wake() => wake.Set();
    public void Dispose() { ended = true; wake.Set(); thread.Join(1000); }

    void Work()
    {
        var idle = Stopwatch.StartNew();
        long next = 0, retry = 0;
        while (!ended)
        {
            GlassPane[] live; lock (panes) live = [.. panes.Where(p => p.IsLive && p.Area.Width > 0)];
            if (live.Length == 0)
            {
                if (screens.Count > 0 && idle.ElapsedMilliseconds > 4000) Close();
                wake.WaitOne(screens.Count > 0 ? 500 : Timeout.Infinite);
                continue;
            }
            idle.Restart();
            long now = Stopwatch.GetTimestamp();
            if (now < next) { Thread.Sleep(Math.Clamp((int)((next - now) * 1000 / Stopwatch.Frequency), 1, 34)); }
            next = Stopwatch.GetTimestamp() + Stopwatch.Frequency / (live.Any(p => p.IsFast) ? 90 : 30);
            try
            {
                foreach (var spot in live.Select(p => p.Area).DistinctBy(a => screens.FirstOrDefault(s => s.Bounds.Meets(a))))
                {
                    var screen = screens.FirstOrDefault(s => s.Bounds.Meets(spot));
                    if (screen == null)
                    {
                        if (Environment.TickCount64 < retry) { wake.WaitOne(100); continue; }
                        screen = Open(spot);
                        if (screen == null) { retry = Environment.TickCount64 + 700; continue; }
                    }
                    bool waits = live.Any(p => p.Needs && screen.HasFrame);
                    var touched = Next(screen, waits ? 0u : 120u);
                    if (touched == null) { screens.Remove(screen); screen.Dispose(); retry = Environment.TickCount64 + 300; continue; }
                    foreach (var pane in live.Where(p => screen.Bounds.Meets(p.Area)))
                        if (screen.HasFrame && (pane.Needs || touched.Any(t => t.Meets(pane.Area)))) Fill(screen, pane);
                }
            }
            catch (Exception e) when (e is COMException or InvalidOperationException) { Close(); retry = Environment.TickCount64 + 1000; }
        }
        Close();
    }

    void Close() { foreach (var s in screens) s.Dispose(); screens.Clear(); }

    Screen? Open(Box spot)
    {
        if (CreateDXGIFactory1(Factory1, out var factory) < 0) return null;
        try
        {
            for (uint a = 0; ; a++)
            {
                nint adapter; if (((delegate* unmanaged<nint, uint, nint*, int>)Slot(factory, 12))(factory, a, &adapter) < 0) return null;
                try
                {
                    for (uint o = 0; ; o++)
                    {
                        nint output; if (((delegate* unmanaged<nint, uint, nint*, int>)Slot(adapter, 7))(adapter, o, &output) < 0) break;
                        try
                        {
                            var desc = stackalloc byte[96];
                            ((delegate* unmanaged<nint, byte*, int>)Slot(output, 7))(output, desc);
                            var bounds = *(Box*)(desc + 64); int rotation = *(int*)(desc + 84);
                            if (!bounds.Meets(spot) || rotation > 1) continue;
                            var s = new Screen { Bounds = bounds };
                            if (D3D11CreateDevice(adapter, 0, 0, 0x20, 0, 0, 7, out s.Device, 0, out s.Context) < 0) return null;
                            if (Marshal.QueryInterface(output, Output1, out var output1) < 0) { s.Dispose(); return null; }
                            nint dup; int hr = ((delegate* unmanaged<nint, nint, nint*, int>)Slot(output1, 22))(output1, s.Device, &dup);
                            Marshal.Release(output1);
                            if (hr < 0) { s.Dispose(); return null; }
                            s.Duplication = dup; s.Last = Make(s, bounds.Width, bounds.Height, false);
                            screens.Add(s);
                            return s;
                        }
                        finally { Marshal.Release(output); }
                    }
                }
                finally { Marshal.Release(adapter); }
            }
        }
        finally { Marshal.Release(factory); }
    }

    static nint Make(Screen s, int w, int h, bool readable)
    {
        var t = new Texture { W = (uint)w, H = (uint)h, Mips = 1, Array = 1, Format = 87, Samples = 1, Usage = readable ? 3u : 0u, Bind = readable ? 0u : 8u, Cpu = readable ? 0x20000u : 0 };
        nint made; int hr = ((delegate* unmanaged<nint, Texture*, nint, nint*, int>)Slot(s.Device, 5))(s.Device, &t, 0, &made);
        return hr < 0 ? throw new InvalidOperationException() : made;
    }

    static List<Box>? Next(Screen s, uint wait)
    {
        FrameInfo info; nint res;
        int hr = ((delegate* unmanaged<nint, uint, FrameInfo*, nint*, int>)Slot(s.Duplication, 8))(s.Duplication, wait, &info, &res);
        if (hr == unchecked((int)0x887A0027)) return [];
        if (hr < 0) return null;
        var touched = new List<Box>();
        if (info.Present != 0)
        {
            Marshal.QueryInterface(res, Texture2D, out var tex);
            ((delegate* unmanaged<nint, nint, nint, void>)Slot(s.Context, 47))(s.Context, s.Last, tex);
            Marshal.Release(tex);
            if (!s.HasFrame || info.Meta == 0) touched.Add(s.Bounds);
            else
            {
                var buffer = new byte[info.Meta];
                fixed (byte* b = buffer)
                {
                    uint used;
                    if (((delegate* unmanaged<nint, uint, byte*, uint*, int>)Slot(s.Duplication, 10))(s.Duplication, info.Meta, b, &used) >= 0 && used > 0) touched.Add(s.Bounds);
                    if (((delegate* unmanaged<nint, uint, byte*, uint*, int>)Slot(s.Duplication, 9))(s.Duplication, info.Meta, b, &used) >= 0)
                        for (int i = 0; i < used / sizeof(Box); i++) { var r = ((Box*)b)[i]; touched.Add(new(r.Left + s.Bounds.Left, r.Top + s.Bounds.Top, r.Right + s.Bounds.Left, r.Bottom + s.Bounds.Top)); }
                }
            }
            s.HasFrame = true;
        }
        Marshal.Release(res);
        ((delegate* unmanaged<nint, int>)Slot(s.Duplication, 14))(s.Duplication);
        return touched;
    }

    static void Fill(Screen s, GlassPane pane)
    {
        Box area; int step, w, h; byte[] raw, spare;
        lock (pane.Gate) { area = pane.Area; step = pane.Step; w = pane.Width; h = pane.Height; raw = pane.Raw; spare = pane.Spare; pane.Needs = false; }
        int aw = w * step, ah = h * step;
        if (s.Staging == 0 || s.StagingW < aw || s.StagingH < ah)
        {
            Free(ref s.Staging);
            s.StagingW = Math.Max(aw, s.StagingW); s.StagingH = Math.Max(ah, s.StagingH);
            s.Staging = Make(s, s.StagingW, s.StagingH, true);
        }
        int left = area.Left - s.Bounds.Left, top = area.Top - s.Bounds.Top;
        int l = Math.Clamp(left, 0, s.Bounds.Width - 1), t = Math.Clamp(top, 0, s.Bounds.Height - 1), r = Math.Clamp(left + aw, l + 1, s.Bounds.Width), b = Math.Clamp(top + ah, t + 1, s.Bounds.Height);
        var part = new Part { L = (uint)l, T = (uint)t, F = 0, R = (uint)r, B = (uint)b, Back = 1 };
        ((delegate* unmanaged<nint, nint, uint, uint, uint, uint, nint, uint, Part*, void>)Slot(s.Context, 46))(s.Context, s.Staging, 0, 0, 0, 0, s.Last, 0, &part);
        var map = stackalloc nint[2];
        if (((delegate* unmanaged<nint, nint, uint, int, uint, nint*, int>)Slot(s.Context, 14))(s.Context, s.Staging, 0, 1, 0, map) < 0) return;
        int pitch = (int)(map[1] & 0xffffffff), pw = r - l, ph = b - t, hop = Math.Max(1, step / 3);
        fixed (byte* to = raw)
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int sr = 0, sg = 0, sb = 0, n = 0;
                    for (int j = hop / 2; j < step; j += hop)
                    {
                        int sy = Math.Clamp(top + y * step + j - t, 0, ph - 1); var row = (byte*)map[0] + sy * pitch;
                        for (int i = hop / 2; i < step; i += hop) { var p = row + Math.Clamp(left + x * step + i - l, 0, pw - 1) * 4; sb += p[0]; sg += p[1]; sr += p[2]; n++; }
                    }
                    var q = to + (y * w + x) * 4; q[0] = (byte)(sb / n); q[1] = (byte)(sg / n); q[2] = (byte)(sr / n); q[3] = 255;
                }
        ((delegate* unmanaged<nint, nint, uint, void>)Slot(s.Context, 15))(s.Context, s.Staging, 0);

        for (int i = 0; i < pane.Passes; i++) { Smear(raw, spare, w, h, pane.Radius); Smear(spare, raw, h, w, pane.Radius); }
        var tint = pane.Tint;
        long now = Stopwatch.GetTimestamp();
        if (pane.TintedAt == 0 || now - pane.TintedAt > Stopwatch.Frequency / 6)
        {
            var px = new Rgb[65]; var look = pane.Look;
            for (int j = 0; j < 5; j++) for (int i = 0; i < 13; i++)
            {
                int x = Math.Clamp((look.Left + look.Width * i / 12) / step, 0, w - 1), y = Math.Clamp((look.Top + look.Height * j / 4) / step, 0, h - 1), k = (y * w + x) * 4;
                px[j * 13 + i] = new(raw[k + 2], raw[k + 1], raw[k]);
            }
            tint = pane.IsWindow ? Tint.ForWindow(px, pane.HasImage ? tint.IsLight : null) : Tint.ForIsland(px, tint.IsLight);
            pane.TintedAt = now;
        }
        Colour(raw, pane.Vivid, tint.Dim);
        lock (pane.Gate)
        {
            if (raw != pane.Raw) return;
            if (pane.HasImage && tint == pane.Tint && raw.AsSpan().SequenceEqual(pane.Shown)) return;
            (pane.Raw, pane.Shown) = (pane.Shown, raw); pane.Tint = tint; pane.HasImage = true;
        }
        pane.Ready?.Invoke();
    }

    static void Smear(byte[] from, byte[] to, int w, int h, int radius)
    {
        int size = radius * 2 + 1;
        fixed (byte* a = from, b = to)
            for (int y = 0; y < h; y++)
            {
                var row = a + y * w * 4;
                for (int c = 0; c < 3; c++)
                {
                    int sum = 0;
                    for (int i = -radius; i <= radius; i++) sum += row[Math.Clamp(i, 0, w - 1) * 4 + c];
                    for (int x = 0; x < w; x++)
                    {
                        b[(x * h + y) * 4 + c] = (byte)((sum + radius) / size);
                        sum += row[Math.Min(x + radius + 1, w - 1) * 4 + c] - row[Math.Max(x - radius, 0) * 4 + c];
                    }
                }
                for (int x = 0; x < w; x++) b[(x * h + y) * 4 + 3] = 255;
            }
    }

    static void Colour(byte[] px, double vivid, double dim)
    {
        int k = (int)(vivid * 256), d = (int)(dim * 256);
        for (int i = 0; i < px.Length; i += 4)
        {
            int b = px[i], g = px[i + 1], r = px[i + 2], l = (r * 54 + g * 183 + b * 19) >> 8;
            px[i] = (byte)(Math.Clamp(l + ((b - l) * k >> 8), 0, 255) * d >> 8);
            px[i + 1] = (byte)(Math.Clamp(l + ((g - l) * k >> 8), 0, 255) * d >> 8);
            px[i + 2] = (byte)(Math.Clamp(l + ((r - l) * k >> 8), 0, 255) * d >> 8);
        }
    }
}

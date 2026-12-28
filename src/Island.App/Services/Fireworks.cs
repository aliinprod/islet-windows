using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Island.App.Services;

/// <summary>Fireworks over the whole screen. Everything beneath stays usable, only darker for a while.</summary>
sealed unsafe class Fireworks
{
    struct Spark { public float Born, X, Y, Vx, Vy, Drag, Fall, Life, Size, Tail, Flicker, Hold, R, G, B; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Class { public uint Size, Style; public nint Proc; public int A, B; public nint Module, Icon, Cursor, Back; public string? Menu; public string Name; public nint Small; }
    [StructLayout(LayoutKind.Sequential)] struct Message { public nint Window; public uint Id; public nint W, L; public uint Time; public Px At; public uint More; }
    [StructLayout(LayoutKind.Sequential)] struct Bits { public int Size, Width, Height; public short Planes, Depth; public int Kind, Bytes, X, Y, Used, Needed; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassEx(in Class c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint CreateWindowEx(int ex, string cls, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint module, nint more);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint DefWindowProc(nint h, uint msg, nint w, nint l);
    [DllImport("user32.dll")] static extern bool DestroyWindow(nint h);
    [DllImport("user32.dll")] static extern bool PeekMessage(out Message m, nint h, uint from, uint to, uint how);
    [DllImport("user32.dll")] static extern nint DispatchMessage(in Message m);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(nint h, nint screen, Px* at, Px* size, nint from, Px* corner, uint key, uint* blend, uint how);
    [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc, in Bits bits, uint usage, out nint data, nint file, uint offset);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    delegate nint Procedure(nint h, uint msg, nint w, nint l);
    static readonly Procedure procedure = DefWindowProc;
    static bool isKnown;

    const float Night = .42f;
    public const double Rise = 1.15, Length = 21;
    readonly Spark[] sparks; readonly int w, h; readonly float unit;
    volatile bool stops;
    public event Action? Ended;
#if PROBE
    public static readonly List<double> Costs = [], Gaps = [];
#endif

    /// <param name="letters">Points that spell the year, around the middle of where it should be, with a height of one.</param>
    public Fireworks(int width, int height, IReadOnlyList<(double X, double Y)> letters, int seed)
    {
        (w, h, unit) = (width, height, height); var all = new List<Spark>(); var r = new Random(seed); double wide = (double)width / height;
        (double, double, double)[] colours = [(1, .32, .26), (1, .78, .34), (.36, .92, .5), (.4, .66, 1), (1, .5, .82), (.72, .5, 1), (.42, .95, .95), (1, .94, .82)];
        double Any(double a, double b) => a + r.NextDouble() * (b - a);
        void Up(double x, double y, double at) { const double k = 1.7; double v = (y - 1.03) * k / (1 - Math.Exp(-k * Rise)); all.Add(new() { Born = (float)(at - Rise), X = (float)(x + Any(-.03, .03)), Y = 1.03f, Vy = (float)v, Drag = (float)k, Life = (float)Rise, Size = 2f, Tail = .3f, Flicker = .35f, R = 1, G = .8f, B = .5f }); }
        void Burst(double x, double y, double at, int kind, double size)
        {
            Up(x, y, at); var c = colours[r.Next(colours.Length)]; var other = colours[r.Next(colours.Length)]; int n = kind == 2 ? 96 : kind == 1 ? 170 : 230; double tilt = Any(.25, .6), lean = Any(-.6, .6);
            for (int i = 0; i < n; i++)
            {
                double z = Any(-1, 1), a = Any(0, 2 * Math.PI), flat = Math.Sqrt(1 - z * z), dx = flat * Math.Cos(a), dy = flat * Math.Sin(a), speed = Any(.92, 1.06);
                if (kind == 2) { a = 2 * Math.PI * i / n; double px = Math.Cos(a), py = Math.Sin(a) * tilt; dx = px * Math.Cos(lean) - py * Math.Sin(lean); dy = px * Math.Sin(lean) + py * Math.Cos(lean); speed = 1.1; }
                bool inner = kind == 0 && i % 4 == 0; if (inner) speed *= .5; var t = kind == 1 ? (1, .74, .36) : inner ? other : c;
                double k = kind == 1 ? 1.35 : 2.1;
                all.Add(new() { Born = (float)at, X = (float)x, Y = (float)y, Vx = (float)(dx * speed * size * k), Vy = (float)(dy * speed * size * k), Drag = (float)k, Fall = kind == 1 ? .15f : .11f, Life = (float)(kind == 1 ? Any(2.4, 3.4) : Any(1.5, 2.4)), Size = (float)Any(1.6, 2.5), Tail = kind == 1 ? .55f : .22f, Flicker = kind == 3 ? .9f : .25f, R = (float)t.Item1, G = (float)t.Item2, B = (float)t.Item3 });
            }
            all.Add(new() { Born = (float)at, X = (float)x, Y = (float)y, Life = .32f, Size = 46, Drag = 1, R = 1, G = .95f, B = .85f, Tail = -1 });
        }
        double Side(int i) => wide * (i % 2 == 0 ? Any(.09, .34) : Any(.66, .91));
        Burst(wide * .22, .33, 0, 0, .2); Burst(wide * .78, .3, .08, 0, .2); Burst(wide * .5, .24, .2, 1, .23);
        const double spelled = 1.5; Up(wide * .5, .46, spelled); double tall = .17;
        foreach (var (x, y) in letters)
        {
            const double k = 3.6; var c = colours[(int)Math.Clamp((x + 1.3) / 2.6 * 5, 0, 4) switch { 0 => 1, 1 => 0, 2 => 4, 3 => 5, _ => 3 }];
            all.Add(new() { Born = (float)spelled, X = (float)(wide * .5), Y = .46f, Vx = (float)(x * tall * k), Vy = (float)(y * tall * k), Drag = (float)k, Fall = .16f, Hold = 4.4f, Life = (float)Any(5.6, 6.4), Size = 2.3f, Tail = .09f, Flicker = .3f, R = (float)c.Item1, G = (float)c.Item2, B = (float)c.Item3 });
        }
        int count = 0; for (double at = 2.4; at < 15.4; at += Any(.42, .72)) { bool early = at < 8; Burst(early ? Side(count) : wide * Any(.12, .88), Any(.16, .46), at, count % 5 == 4 ? 1 : count % 7 == 3 ? 2 : count % 3 == 1 ? 3 : 0, Any(.15, .23)); count++; }
        for (int i = 0; i < 9; i++) Burst(wide * (.1 + .1 * i), Any(.16, .36), 16.4 + Math.Abs(i - 4) * .11, i % 2 == 0 ? 1 : 0, Any(.18, .25));
        sparks = [.. all.OrderBy(s => s.Born)];
    }

    /// <summary>Adds a soft round light. Where lights meet they get brighter.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    void Dot(byte* px, int from, int to, float x, float y, float r, float cr, float cg, float cb)
    {
        if (y + r + 1 < from || y - r > to) return; int left = Math.Max(0, (int)(x - r)), right = Math.Min(w - 1, (int)(x + r) + 1), top = Math.Max(from, (int)(y - r)), low = Math.Min(to - 1, (int)(y + r) + 1); var colour = Vector128.Create(cb, cg, cr, MathF.Max(cr, MathF.Max(cg, cb))) * (255 / (r * r * r * r));
        for (int j = top; j <= low; j++)
        {
            float dy = j - y, room = r * r - dy * dy; if (room <= 0) continue; byte* p = px + ((long)j * w + left) * 4;
            for (int i = left; i <= right; i++, p += 4)
            {
                float dx = i - x, f = MathF.Max(0, room - dx * dx); var sum = Sse2.Add(Sse41.ConvertToVector128Int32(p), Sse2.ConvertToVector128Int32WithTruncation(colour * (f * f)));
                var half = Sse2.PackSignedSaturate(sum, sum); *(uint*)p = Sse2.PackUnsignedSaturate(half, half).AsUInt32().ToScalar();
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static (float X, float Y) At(in Spark s, float age)
    {
        float e = (1 - MathF.Exp(-s.Drag * age)) / s.Drag, late = MathF.Max(0, age - s.Hold), fall = s.Fall == 0 ? 0 : s.Hold > 0 ? s.Fall * late * late / 2 : s.Fall * (age - e) / s.Drag;
        return (s.X + s.Vx * e, s.Y + s.Vy * e + fall);
    }

    /// <param name="light">How much of it shows, from 0 to 1.</param>
    void Draw(byte* px, double time, float light)
    {
        float night = Night * light * (float)Math.Clamp(Math.Min((time + Rise) / .9, (Length - time) / 2.2), 0, 1);
        const int bands = 20; int tall = (h + bands - 1) / bands; Parallel.For(0, bands, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 5) }, i => { if (i * tall < h) Draw(px, time, light, night, i * tall, Math.Min(h, (i + 1) * tall)); });
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    void Draw(byte* px, double time, float light, float night, int from, int to)
    {
        new Span<uint>(px + (long)from * w * 4, w * (to - from)).Fill((uint)(night * 255) << 24); if (light <= 0) return;
        float scale = unit / 1440f; int n = 0;
        foreach (ref readonly var s in sparks.AsSpan())
        {
            n++; float age = (float)time - s.Born; if (age < 0) break; if (age > s.Life) continue;
            if (s.Tail < 0) { float g = 1 - age / s.Life; Dot(px, from, to, s.X * unit, s.Y * unit, s.Size * 2.6f * scale * (1 + age * 3), g * g * .42f * light, g * g * .4f * light, g * g * .34f * light); continue; }
            float left = 1 - age / s.Life, bright = MathF.Min(1, left * 2.6f); if (s.Flicker > 0 && left < .7f) bright *= 1 - s.Flicker * (.5f + .5f * MathF.Sin(n * 7.3f + age * 47)); bright *= light;
            float white = MathF.Max(0, 1 - age * 3.4f) * .75f, r = s.R + (1 - s.R) * white, g2 = s.G + (1 - s.G) * white, b = s.B + (1 - s.B) * white; var (x, y) = At(s, age); x *= unit; y *= unit;
            float size = s.Size * scale, tail = MathF.Min(s.Tail, age), far = size * 8 + tail * unit * .6f; if (y + far < from || y - far > to) continue;
            Dot(px, from, to, x, y, size * 7.5f, s.R * bright * .26f, s.G * bright * .26f, s.B * bright * .26f); Dot(px, from, to, x, y, MathF.Max(1.6f, size * 1.8f), MathF.Min(1, r + .3f) * bright, MathF.Min(1, g2 + .3f) * bright, MathF.Min(1, b + .3f) * bright);
            if (tail <= 0) continue; var (ox, oy) = At(s, age - tail); float way = MathF.Sqrt((ox * unit - x) * (ox * unit - x) + (oy * unit - y) * (oy * unit - y)); int steps = Math.Min(40, (int)(way / MathF.Max(1.2f, size * .95f)));
            for (int i = 1; i <= steps; i++) { float p = (float)i / (steps + 1), q = (1 - p) * (1 - p) * bright * .62f; var (tx, ty) = At(s, age - tail * p); Dot(px, from, to, tx * unit, ty * unit, MathF.Max(1.4f, size * 1.6f * (1 - p * .5f)), s.R * q, s.G * q, s.B * q); }
        }
    }

    public void Stop() => stops = true;

    /// <summary>Goes off in <paramref name="wait"/> seconds, just beneath the window <paramref name="over"/>.</summary>
    public void Start(int left, int top, nint over, double wait)
    {
        new Thread(() =>
        {
            long start = Stopwatch.GetTimestamp() + (long)(wait * Stopwatch.Frequency); while (!stops && Stopwatch.GetElapsedTime(start).TotalSeconds < -Rise) Thread.Sleep(15);
            if (!stops) Play(left, top, over, start); Ended?.Invoke();
        }) { IsBackground = true, Name = "Fireworks" }.Start();
    }

    void Play(int left, int top, nint over, long start)
    {
        var module = Native.GetModuleHandle(null);
        if (!isKnown) { RegisterClassEx(new Class { Size = (uint)Marshal.SizeOf<Class>(), Proc = Marshal.GetFunctionPointerForDelegate(procedure), Module = module, Name = "Islet.Fireworks" }); isKnown = true; }
        nint window = CreateWindowEx(0x80000 | Native.Transparent | Native.ToolWindow | Native.NoActivate | 8, "Islet.Fireworks", "", 0x80000000, left, top, w, h, 0, 0, module, 0); if (window == 0) return;
        nint screen = Native.GetDC(0), dc = Native.CreateCompatibleDC(screen), bitmap = CreateDIBSection(dc, new Bits { Size = 40, Width = w, Height = -h, Planes = 1, Depth = 32 }, 0, out var data, 0, 0), old = Native.SelectObject(dc, bitmap);
        try
        {
            if (data == 0) return; bool shown = false, held = true; double stopped = -1, before = -9; Px at = new(left, top), size = new(w, h), corner = default; uint blend = 0x01FF0000;
            while (true)
            {
                while (PeekMessage(out var m, 0, 0, 0, 1)) DispatchMessage(m);
                double time = Stopwatch.GetElapsedTime(start).TotalSeconds; bool pressed = Native.GetAsyncKeyState(1) < 0; if (pressed && !held && time > .4) stops = true; held = pressed;
                if (stops && stopped < 0) stopped = time; float light = stopped < 0 ? 1 : (float)Math.Max(0, 1 - (time - stopped) / .5); if (light <= 0 || time > Length) return;
                Draw((byte*)data, time, light); UpdateLayeredWindow(window, screen, &at, &size, dc, &corner, 0, &blend, 2);
                if (!shown) { shown = true; Native.SetWindowPos(window, over, 0, 0, 0, 0, 0x53); }
#if PROBE
                Costs.Add((Stopwatch.GetElapsedTime(start).TotalSeconds - time) * 1000); if (before > -5) Gaps.Add((time - before) * 1000);
#endif
                before = time; do if (DwmFlush() < 0) Thread.Sleep(8); while (Stopwatch.GetElapsedTime(start).TotalSeconds - before < .0115);
            }
        }
        finally { DestroyWindow(window); Native.SelectObject(dc, old); Native.DeleteObject(bitmap); Native.DeleteDC(dc); Native.ReleaseDC(0, screen); }
    }

#if PROBE
    public byte[] Picture(double time, out double cost) { var all = new byte[w * h * 4]; fixed (byte* p = all) { Draw(p, time, 1); long at = Stopwatch.GetTimestamp(); Draw(p, time, 1); cost = Stopwatch.GetElapsedTime(at).TotalMilliseconds; } return all; }
#endif
}

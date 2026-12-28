using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Island.App.Services;

sealed record SoundOutput(string Id, string Name, bool IsHeadphones, Guid Device = default)
{
    const string Charge = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";
    /// <summary>What Windows knows about the battery, which only some Bluetooth headphones report.</summary>
    public async Task<int?> Battery()
    {
        if (Device == default) return null;
        try
        {
            foreach (var d in await Windows.Devices.Enumeration.DeviceInformation.FindAllAsync($"System.Devices.ContainerId:=\"{{{Device}}}\"", [Charge], Windows.Devices.Enumeration.DeviceInformationKind.Device))
                if (d.Properties.TryGetValue(Charge, out var v) && v is byte p && p <= 100) return p;
        }
        catch (Exception e) when (e is COMException or ArgumentException) { }
        return null;
    }
}

sealed class Sound : IDisposable
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator;
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfig;
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int state, out IDeviceList list);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice? device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice? device);
        [PreserveSig] int RegisterEndpointNotificationCallback(INotice notice);
        [PreserveSig] int UnregisterEndpointNotificationCallback(INotice notice);
    }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceList { [PreserveSig] int GetCount(out uint n); [PreserveSig] int Item(uint i, out IDevice device); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice
    {
        [PreserveSig] int Activate(in Guid id, int context, nint args, [MarshalAs(UnmanagedType.IUnknown)] out object made);
        [PreserveSig] int OpenPropertyStore(int access, out IStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }
    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IStore { [PreserveSig] int GetCount(out uint n); [PreserveSig] int GetAt(uint i, out Key key); [PreserveSig] int GetValue(in Key key, out Value value); }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] readonly struct Key(Guid id, int n) { readonly Guid id = id; readonly int n = n; }
    [StructLayout(LayoutKind.Sequential)] struct Value { public ushort Type, A, B, C; public nint Data, More; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Value v);
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ILevel
    {
        [PreserveSig] int RegisterControlChangeNotify(ILevelNotice n); [PreserveSig] int UnregisterControlChangeNotify(ILevelNotice n);
        [PreserveSig] int GetChannelCount(out uint n); [PreserveSig] int SetMasterVolumeLevel(float db, in Guid c); [PreserveSig] int SetMasterVolumeLevelScalar(float level, in Guid c);
        [PreserveSig] int GetMasterVolumeLevel(out float db); [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint ch, float db, in Guid c); [PreserveSig] int SetChannelVolumeLevelScalar(uint ch, float level, in Guid c);
        [PreserveSig] int GetChannelVolumeLevel(uint ch, out float db); [PreserveSig] int GetChannelVolumeLevelScalar(uint ch, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, in Guid c); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
    [ComVisible(true), Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ILevelNotice { [PreserveSig] int OnNotify(nint data); }
    [ComVisible(true), Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface INotice
    {
        [PreserveSig] int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int state);
        [PreserveSig] int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string? id);
        [PreserveSig] int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PropertyId key);
    }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] public struct PropertyId { public Guid Set; public int Id; }
    [ComVisible(true)] public sealed class Notices(Action level, Action device) : ILevelNotice, INotice
    {
        public int OnNotify(nint data) { level(); return 0; }
        public int OnDeviceStateChanged(string id, int state) => 0;
        public int OnDeviceAdded(string id) => 0;
        public int OnDeviceRemoved(string id) => 0;
        public int OnDefaultDeviceChanged(int flow, int role, string? id) { if (flow == 0 && role == 1) device(); return 0; }
        public int OnPropertyValueChanged(string id, PropertyId key) => 0;
    }

    static readonly Guid LevelId = new("5CDF2C82-841E-4546-9722-0CF74078229A");
    static readonly Key NameKey = new(new("a45c254e-df1c-4efd-8020-67d146a850e0"), 14), FormKey = new(new("1da5d803-d492-4edd-8c23-e0c0ffee7f0e"), 0), DeviceKey = new(new("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), 2);
    readonly Dispatcher ui;
    readonly Notices notices;
    IDevices? devices;
    ILevel? speaker;
    bool mutedByUs;

    public event Action? LevelChanged;
    public event Action<SoundOutput>? OutputChanged;
    public SoundOutput? Output { get; private set; }

    public Sound(Dispatcher ui)
    {
        this.ui = ui;
        notices = new(() => ui.BeginInvoke(() => LevelChanged?.Invoke()), () => ui.BeginInvoke(() => Attach(true)));
        try { devices = (IDevices)new DeviceEnumerator(); devices.RegisterEndpointNotificationCallback(notices); Attach(false); }
        catch (COMException) { devices = null; }
    }

    static ILevel? LevelOf(IDevice? d) => d != null && d.Activate(LevelId, 23, 0, out var o) >= 0 ? (ILevel)o : null;

    static SoundOutput? Read(IDevice? d)
    {
        if (d == null || d.GetId(out var id) < 0 || d.OpenPropertyStore(0, out var store) < 0) return null;
        string name = "Sound"; int form = 0;
        if (store.GetValue(NameKey, out var v) >= 0) { if (v.Type == 31) name = Marshal.PtrToStringUni(v.Data) ?? name; PropVariantClear(ref v); }
        if (store.GetValue(FormKey, out v) >= 0) { form = (int)v.Data; PropVariantClear(ref v); }
        var device = Guid.Empty; if (store.GetValue(DeviceKey, out v) >= 0) { if (v.Type == 72 && v.Data != 0) device = Marshal.PtrToStructure<Guid>(v.Data); PropVariantClear(ref v); }
        int cut = name.LastIndexOf(" (", StringComparison.Ordinal);
        bool ears = form is 3 or 5;
        if (cut > 0 && name.EndsWith(')') && ears) name = name[(cut + 2)..^1];
        return new(id, name, ears, device);
    }

    void Attach(bool tells)
    {
        if (devices == null) return;
        try
        {
            speaker?.UnregisterControlChangeNotify(notices);
            devices.GetDefaultAudioEndpoint(0, 1, out var d);
            speaker = LevelOf(d); speaker?.RegisterControlChangeNotify(notices);
            var was = Output?.Id; Output = Read(d);
            if (tells && Output != null && Output.Id != was) OutputChanged?.Invoke(Output);
        }
        catch (COMException) { }
    }

    public List<SoundOutput> Outputs()
    {
        var all = new List<SoundOutput>();
        if (devices == null || devices.EnumAudioEndpoints(0, 1, out var list) < 0 || list.GetCount(out var n) < 0) return all;
        for (uint i = 0; i < n; i++) if (list.Item(i, out var d) >= 0 && Read(d) is { } o) all.Add(o);
        return all;
    }

    public unsafe void Use(SoundOutput output)
    {
        try
        {
            var made = new PolicyConfig(); nint unknown = Marshal.GetIUnknownForObject(made), config = 0;
            if (Marshal.QueryInterface(unknown, new Guid("f8679f50-850a-41cf-9c72-430f290290c8"), out config) >= 0)
            {
                fixed (char* id = output.Id) for (int role = 0; role < 3; role++) ((delegate* unmanaged<nint, char*, int, int>)(*(nint**)config)[13])(config, id, role);
                Marshal.Release(config);
            }
            Marshal.Release(unknown);
        }
        catch (COMException) { }
    }

    public double Level { get => speaker != null && speaker.GetMasterVolumeLevelScalar(out var l) >= 0 ? l : 0; set => speaker?.SetMasterVolumeLevelScalar((float)Math.Clamp(value, 0, 1), Guid.Empty); }
    public bool IsMuted { get => speaker != null && speaker.GetMute(out var m) >= 0 && m; set => speaker?.SetMute(value, Guid.Empty); }

    public bool MuteMicrophone(bool mute)
    {
        if (devices == null || !mute && !mutedByUs) return false;
        try
        {
            devices.GetDefaultAudioEndpoint(1, 2, out var d);
            if (LevelOf(d) is not { } mic || mic.SetMute(mute, Guid.Empty) < 0) return false;
            mutedByUs = mute; return true;
        }
        catch (COMException) { return false; }
    }

    public void Dispose()
    {
        MuteMicrophone(false);
        try { speaker?.UnregisterControlChangeNotify(notices); devices?.UnregisterEndpointNotificationCallback(notices); } catch (COMException) { }
        devices = null; speaker = null;
    }
}

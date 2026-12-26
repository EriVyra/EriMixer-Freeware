using System.Runtime.InteropServices;

namespace EriMixer;

// Windows' internal WinRT audio policy ABI, also used by EarTrumpet. See ROUTING_PREVIEW.md.
// Raw IInspectable vtable calls avoid unsupported HSTRING/WinRT RCW marshaling on .NET 8.
internal sealed class WindowsAppAudioPolicy : IAppAudioPolicy, IDisposable
{
    private IntPtr factory;
    private bool initialized;
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int SetEndpoint(IntPtr self, uint pid, int flow, int role, IntPtr endpoint);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetEndpoint(IntPtr self, uint pid, int flow, int role, out IntPtr endpoint);
    private readonly SetEndpoint set;
    private readonly GetEndpoint get;

    public WindowsAppAudioPolicy()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17134))
            throw new PlatformNotSupportedException("Application routing requires Windows 10 1803 or newer.");
        int hr = RoInitialize(0); // STA; WPF normally already initialized it.
        if (hr >= 0) initialized = true;
        else if (hr != unchecked((int)0x80010106)) Marshal.ThrowExceptionForHR(hr);
        try
        {
            using var name = new HString("Windows.Media.Internal.AudioPolicyConfig");
            var iid = new Guid(OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)
                ? "ab3d4648-e242-459f-b02f-541c70306324" : "2a59116d-6c4f-45e0-a74f-707e3fef9258");
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(name.Handle, ref iid, out factory));
            var vtable = Marshal.ReadIntPtr(factory);
            // IUnknown (3) + IInspectable (3) + nineteen unused policy methods.
            set = Marshal.GetDelegateForFunctionPointer<SetEndpoint>(Marshal.ReadIntPtr(vtable, 25 * IntPtr.Size));
            get = Marshal.GetDelegateForFunctionPointer<GetEndpoint>(Marshal.ReadIntPtr(vtable, 26 * IntPtr.Size));
        }
        catch { Dispose(); throw; }
    }

    public string? Get(uint processId, int role)
    {
        ObjectDisposedException.ThrowIf(factory == IntPtr.Zero, this);
        IntPtr value = IntPtr.Zero;
        try
        {
            Marshal.ThrowExceptionForHR(get(factory, processId, 0, role, out value)); // Render only.
            var buffer = WindowsGetStringRawBuffer(value, out uint length);
            return AppOutputRouting.UnpackEndpoint(length == 0 ? null : Marshal.PtrToStringUni(buffer, checked((int)length)));
        }
        finally { if (value != IntPtr.Zero) WindowsDeleteString(value); }
    }

    public void Set(uint processId, int role, string? endpointId)
    {
        ObjectDisposedException.ThrowIf(factory == IntPtr.Zero, this);
        if (processId == 0) throw new ArgumentOutOfRangeException(nameof(processId));
        using var value = new HString(endpointId == null ? null : AppOutputRouting.PackEndpoint(endpointId));
        Marshal.ThrowExceptionForHR(set(factory, processId, 0, role, value.Handle));
    }

    public void Dispose()
    {
        if (factory != IntPtr.Zero) { Marshal.Release(factory); factory = IntPtr.Zero; }
        if (initialized) { RoUninitialize(); initialized = false; }
    }

    private sealed class HString : IDisposable
    {
        public IntPtr Handle { get; }
        public HString(string? value)
        {
            if (value == null) return;
            Marshal.ThrowExceptionForHR(WindowsCreateString(value, (uint)value.Length, out var handle));
            Handle = handle;
        }
        public void Dispose() { if (Handle != IntPtr.Zero) WindowsDeleteString(Handle); }
    }

    [DllImport("combase.dll")] private static extern int RoInitialize(uint type);
    [DllImport("combase.dll")] private static extern void RoUninitialize();
    [DllImport("combase.dll")] private static extern int RoGetActivationFactory(IntPtr name, ref Guid iid, out IntPtr factory);
    [DllImport("combase.dll", CharSet = CharSet.Unicode)] private static extern int WindowsCreateString(string value, uint length, out IntPtr result);
    [DllImport("combase.dll")] private static extern int WindowsDeleteString(IntPtr value);
    [DllImport("combase.dll")] private static extern IntPtr WindowsGetStringRawBuffer(IntPtr value, out uint length);
}

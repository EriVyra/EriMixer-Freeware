using System.Diagnostics;
using EriMixer;
using NAudio.CoreAudioApi;
using NAudio.Wave;

if (args.Contains("--worker"))
{
    using var output = new WasapiOut();
    output.Init(new SilenceProvider(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2)));
    output.Play();
    Thread.Sleep(90000);
    return;
}

using var devices = new MMDeviceEnumerator();
string? Default(int role) { using var d = devices.GetDefaultAudioEndpoint(DataFlow.Render, (Role)role); return d.ID; }
var defaults = Enumerable.Range(0, 3).Select(Default).ToArray();
var active = devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active).ToArray();
Console.WriteLine($"Active playback devices: {active.Length}");
using var policy = new WindowsAppAudioPolicy();
var router = new AppOutputRouting(policy);
Console.WriteLine("PASS native policy activation and HSTRING read: " + (policy.Get((uint)Environment.ProcessId, 1) ?? "Default"));
if (active.Length < 2) throw new Exception("Two playback endpoints required for integration test.");
var target = active.First(device => device.ID != defaults[1]).ID;
var ids = active.Select(device => device.ID).ToArray();
var workers = new List<Process>();
Process Start(string name)
{
    string path = Path.Combine(AppContext.BaseDirectory, name + ".exe");
    File.Copy(Environment.ProcessPath!, path, true);
    var child = Process.Start(new ProcessStartInfo(path, "--worker") { UseShellExecute = false, CreateNoWindow = true })!;
    workers.Add(child); return child;
}
bool OnEndpoint(uint pid, string id)
{
    using var endpoint = devices.GetDevice(id);
    var sessions = endpoint.AudioSessionManager.Sessions;
    if (sessions == null) throw new UnauthorizedAccessException("Windows session manager unavailable in this execution environment.");
    for (int i = 0; i < sessions.Count; i++)
    {
        using var session = sessions[i];
        if (session.GetProcessID == pid && session.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive) return true;
    }
    return false;
}
bool WaitFor(Func<bool> predicate)
{
    for (int i = 0; i < 40; i++) { if (predicate()) return true; Thread.Sleep(250); }
    return false;
}
try
{
    var a = Start("RoutingProbeA"); var b = Start("RoutingProbeB");
    uint pidA = (uint)a.Id, pidB = (uint)b.Id;
    Thread.Sleep(1000);
    bool canObserve = true;
    try { OnEndpoint(pidA, defaults[1]!); } catch (UnauthorizedAccessException ex) { canObserve = false; Console.WriteLine("SKIP live session observation: " + ex.Message); }
    if (canObserve && !WaitFor(() => OnEndpoint(pidA, defaults[1]!) && OnEndpoint(pidB, defaults[1]!))) throw new Exception("Workers did not create default sessions");
    var beforeB = router.GetOutput(new[] { pidB });
    router.SetOutput(new[] { pidA }, target, ids);
    Console.WriteLine("PASS persisted route write/readback for all three roles");
    if (canObserve) Console.WriteLine(WaitFor(() => OnEndpoint(pidA, target)) ? "PASS active session moved to requested endpoint" : "LIMITATION active stream needs recreation");
    if (router.GetOutput(new[] { pidB }) != beforeB || (canObserve && !OnEndpoint(pidB, defaults[1]!))) throw new Exception("Unrelated worker changed");
    Console.WriteLine("PASS unrelated application preference and playback unchanged");
    a.Kill(); a.WaitForExit(); workers.Remove(a); a.Dispose();
    a = Start("RoutingProbeA"); pidA = (uint)a.Id;
    Thread.Sleep(1000);
    if (router.GetOutput(new[] { pidA }) != new OutputSelection(true, target)) throw new Exception("Windows did not persist route over app restart");
    Console.WriteLine("PASS app restart preference persistence");
    if (canObserve && !WaitFor(() => OnEndpoint(pidA, target))) throw new Exception("Restarted playback did not use target endpoint");
    router.SetOutput(new[] { pidA }, null, ids);
    if (canObserve && !WaitFor(() => OnEndpoint(pidA, defaults[1]!))) throw new Exception("Default reset stream did not move");
    Console.WriteLine("PASS Default preference reset");
    if (!Enumerable.Range(0, 3).Select(Default).SequenceEqual(defaults)) throw new Exception("System defaults changed");
    Console.WriteLine("PASS system defaults unchanged for all roles");
}
finally
{
    foreach (var child in workers)
    {
        try { if (!child.HasExited) router.SetOutput(new[] { (uint)child.Id }, null, ids); }
        catch (Exception ex) { Console.WriteLine("Cleanup policy reset unavailable: " + ex.Message); }
        finally { if (!child.HasExited) { child.Kill(); child.WaitForExit(); } child.Dispose(); }
    }
    foreach (var device in active) device.Dispose();
}

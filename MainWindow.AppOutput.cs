using System.Diagnostics;
using System.Windows;
using System.Windows.Controls.Primitives;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace EriMixer;

public partial class MainWindow
{
    private static string SessionIdentity(AudioSessionControl session)
    {
        uint pid = session.GetProcessID;
        if (pid == 0) return "System Sounds";
        try
        {
            using var process = Process.GetProcessById(checked((int)pid));
            // Avoid joining unrelated executables just because their filenames match.
            return process.MainModule?.FileName?.ToUpperInvariant() ?? $"Audio session {pid}";
        }
        catch { return $"Audio session {pid}"; }
    }

    private Dictionary<string, List<AudioSessionControl>> CollectPlaybackSessions()
    {
        var grouped = new Dictionary<string, List<AudioSessionControl>>();
        var endpoints = new List<MMDevice>();
        var failures = new List<Exception>();
        try
        {
            foreach (var endpoint in devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                endpoints.Add(endpoint);
                try
                {
                    var sessions = endpoint.AudioSessionManager.Sessions;
                    if (sessions == null)
                        throw new InvalidOperationException("Windows did not grant access to application audio sessions. Run the preview from your normal desktop session.");
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var session = sessions[i];
                        try
                        {
                            if (session.State == AudioSessionState.AudioSessionStateExpired) { session.Dispose(); continue; }
                            var key = SessionIdentity(session);
                            if (!grouped.TryGetValue(key, out var list)) grouped[key] = list = new();
                            list.Add(session);
                        }
                        catch { session.Dispose(); }
                    }
                }
                catch (Exception ex) { failures.Add(ex); Debug.WriteLine(ex); } // Hot-unplug must not hide other outputs.
            }
            if (endpoints.Count > 0 && failures.Count == endpoints.Count)
                throw new AggregateException("Could not read application audio sessions.", failures);
        }
        catch
        {
            foreach (var session in grouped.Values.SelectMany(value => value)) session.Dispose();
            foreach (var endpoint in endpoints) endpoint.Dispose();
            throw;
        }
        ReleasePlaybackSessions();
        sessionEndpoints = endpoints;
        return grouped;
    }

    private void ReleasePlaybackSessions()
    {
        foreach (var session in rows.Values.SelectMany(row => row.Sessions)) session.Dispose();
        foreach (var endpoint in sessionEndpoints) endpoint.Dispose();
        sessionEndpoints.Clear();
    }

    private uint[] CurrentApplicationPids(string key, SessionRow row, bool requireLiveSession = true)
    {
        if (!rows.TryGetValue(key, out var current) || !ReferenceEquals(row, current))
            throw new InvalidOperationException("This application has closed. Refresh the application list.");
        return row.Sessions.Where(session => (!requireLiveSession || session.State != AudioSessionState.AudioSessionStateExpired) && SessionIdentity(session) == key)
            .Select(session => session.GetProcessID).Where(pid => pid != 0).Distinct().ToArray();
    }

    private void OpenApplicationOutputMenu(System.Windows.Controls.Button button, string key, SessionRow row)
    {
        WindowsAppAudioPolicy? policy = null;
        System.Windows.Threading.DispatcherTimer? monitor = null;
        try
        {
            policy = new WindowsAppAudioPolicy();
            var router = new AppOutputRouting(policy);
            var selected = router.GetOutput(CurrentApplicationPids(key, row));
            var choices = GetActiveDevices(DataFlow.Render);
            var popup = CreateSelectorPopup(button, PlacementMode.Bottom, 260, out var options);
            var entries = new List<(string? Id, System.Windows.Controls.Button Button)>();
            // Ensure native factory and timer are released even when the owner hides.
            var ownedPolicy = policy;
            popup.Closed += (_, _) => { monitor?.Stop(); ownedPolicy.Dispose(); };
            policy = null; // Ownership passed to popup.

            void UpdateChecks()
            {
                try
                {
                    // Preference reads can continue while Windows recreates the stream.
                    var actual = router.GetOutput(CurrentApplicationPids(key, row, requireLiveSession: false));
                    var active = GetActiveDevices(DataFlow.Render);
                    foreach (var entry in entries)
                    {
                        SetSelectorOptionState(entry.Button, actual.IsUniform && StringComparer.OrdinalIgnoreCase.Equals(actual.EndpointId, entry.Id));
                        entry.Button.IsEnabled = entry.Id == null || active.Any(device => device.Id == entry.Id);
                    }
                }
                catch (Exception ex)
                {
                    foreach (var entry in entries) { SetSelectorOptionState(entry.Button, false); entry.Button.IsEnabled = false; }
                    ShowDeviceSelectionError("Could not read application output: " + ex.Message);
                }
            }

            void Add(string? id, string label, bool enabled = true)
            {
                var option = CreateSelectorOption(label, selected.IsUniform && StringComparer.OrdinalIgnoreCase.Equals(selected.EndpointId, id), _ =>
                {
                    try
                    {
                        // Refresh PIDs and endpoints immediately before writing; never route a stale row.
                        RefreshSessions();
                        router.SetOutput(CurrentApplicationPids(key, row), id, GetActiveDevices(DataFlow.Render).Select(device => device.Id));
                        DeviceSelectionStatus.Visibility = Visibility.Collapsed;
                        // The normal timer discovers the replacement stream. An
                        // immediate refresh can catch only the invalidated old stream.
                    }
                    catch (Exception ex) { ShowDeviceSelectionError("Could not route this application: " + ex.Message); }
                    UpdateChecks(); // Keep menu open, show the preference Windows actually returned.
                });
                option.IsEnabled = enabled;
                entries.Add((id, option));
                options.Children.Add(option);
            }

            Add(null, "Default (System)");
            foreach (var device in choices) Add(device.Id, device.Name);
            if (selected.IsUniform && selected.EndpointId != null && !choices.Any(device => device.Id == selected.EndpointId))
                Add(selected.EndpointId, "Saved output (disconnected)", false);
            monitor = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            monitor.Tick += (_, _) => UpdateChecks();
            monitor.Start();
            entries.FirstOrDefault(entry => entry.Button.IsEnabled && selected.IsUniform && StringComparer.OrdinalIgnoreCase.Equals(entry.Id, selected.EndpointId)).Button?.Focus();
        }
        catch (Exception ex)
        {
            monitor?.Stop();
            policy?.Dispose();
            CloseSelectorPopup();
            ShowDeviceSelectionError("Application output routing is unavailable: " + ex.Message);
        }
    }
}

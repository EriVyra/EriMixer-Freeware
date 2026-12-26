namespace EriMixer;

internal interface IAppAudioPolicy
{
    string? Get(uint processId, int role);
    void Set(uint processId, int role, string? endpointId);
}

internal readonly record struct OutputSelection(bool IsUniform, string? EndpointId);

// Policy only: device discovery and native interop stay outside this testable unit.
internal sealed class AppOutputRouting(IAppAudioPolicy policy)
{
    private const string Prefix = @"\\?\SWD#MMDEVAPI#";
    private const string Suffix = "#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
    internal static string PackEndpoint(string id) => Prefix + id + Suffix;
    internal static string? UnpackEndpoint(string? id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (id.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) id = id[Prefix.Length..];
        if (id.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase)) id = id[..^Suffix.Length];
        return id;
    }

    private static uint[] Targets(IEnumerable<uint> ids)
    {
        var targets = ids.Where(id => id != 0).Distinct().ToArray();
        if (targets.Length == 0) throw new InvalidOperationException("This application no longer has a routable audio session.");
        return targets;
    }

    public OutputSelection GetOutput(IEnumerable<uint> processIds)
    {
        var values = Targets(processIds).SelectMany(pid => Enumerable.Range(0, 3).Select(role => policy.Get(pid, role))).ToArray();
        return new(values.All(value => StringComparer.OrdinalIgnoreCase.Equals(value, values[0])), values[0]);
    }

    public void SetOutput(IEnumerable<uint> processIds, string? endpointId, IEnumerable<string> activeEndpointIds)
    {
        var targets = Targets(processIds);
        if (endpointId != null && !activeEndpointIds.Contains(endpointId, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("That output device is no longer connected. Reopen the menu to refresh devices.");
        // Capture before any writes; on a partial failure restore only this operation's changes.
        var before = targets.SelectMany(pid => Enumerable.Range(0, 3).Select(role => (Pid: pid, Role: role, Endpoint: policy.Get(pid, role)))).ToArray();
        var changed = new List<(uint Pid, int Role, string? Endpoint)>();
        try
        {
            foreach (var item in before)
            {
                changed.Add(item);
                policy.Set(item.Pid, item.Role, endpointId);
                if (!StringComparer.OrdinalIgnoreCase.Equals(policy.Get(item.Pid, item.Role), endpointId))
                    throw new InvalidOperationException("Windows did not confirm the requested application output preference.");
            }
        }
        catch (Exception failure)
        {
            var errors = new List<Exception> { failure };
            foreach (var item in changed.AsEnumerable().Reverse())
                try { policy.Set(item.Pid, item.Role, item.Endpoint); } catch (Exception rollback) { errors.Add(rollback); }
            if (errors.Count > 1) throw new AggregateException("Routing failed and Windows could not fully restore the previous preference. Check this application's output in Windows Settings.", errors);
            throw;
        }
    }
}

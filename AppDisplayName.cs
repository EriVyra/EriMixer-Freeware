namespace EriMixer;

// Session identity may include a complete executable path for collision-free routing.
// Keep that identity internal; the mixer may be visible during streaming/screensharing.
internal static class AppDisplayName
{
    internal static string FromIdentity(string identity)
    {
        int separator = Math.Max(identity.LastIndexOf('\\'), identity.LastIndexOf('/'));
        return separator < 0 ? identity : identity[(separator + 1)..];
    }
}

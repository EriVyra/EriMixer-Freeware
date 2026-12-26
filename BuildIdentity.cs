namespace EriMixer;

internal static class BuildIdentity
{
    internal static string SettingsDirectory => IsPreview
        ? System.IO.Path.Combine(AppContext.BaseDirectory, "settings")
        : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name);
#if ERIMIXER_PREVIEW
    internal const string Name = "EriMixer.Preview";
    internal const bool IsPreview = true;
#else
    internal const string Name = "EriMixer";
    internal const bool IsPreview = false;
#endif
}

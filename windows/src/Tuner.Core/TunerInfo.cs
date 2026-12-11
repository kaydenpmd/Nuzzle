using System.Reflection;

namespace Tuner.Core;

/// <summary>
/// Which build this is. VersionPrefix in Directory.Build.props is the only
/// number a human sets; CI supplies the build number (a commit count) and the
/// short SHA. A local build reports build 0, shown as "dev". The same scheme
/// as Issun's IssunInfo.
/// </summary>
public static class TunerInfo
{
    private static readonly Assembly Assembly = typeof(TunerInfo).Assembly;

    public static string Version { get; } =
        (Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
        .Split('+')[0];

    public static int Build { get; } =
        int.TryParse(Metadata("TunerBuild"), out var n) ? n : 0;

    public static string Commit { get; } = Metadata("TunerCommit") ?? "local";

    /// <summary>"1.0.0 (12)", or "1.0.0 (dev)".</summary>
    public static string Display => Build > 0 ? $"{Version} ({Build})" : $"{Version} (dev)";

    /// <summary>The toy log's first line, in the app and in a screenshot.</summary>
    public static string LogTitle(bool demo) => "Nuzzle " + Display + (demo ? ", with a pretend toy" : "");

    private static string? Metadata(string key) =>
        Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value;
}

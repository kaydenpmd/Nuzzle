using System.Reflection;

namespace Tuner.Core;

/// <summary>
/// Which build this is. The version is the date of the commit CI built, with
/// the dev label Directory.Build.props sets, and CI supplies the short SHA.
/// There's no build number, the owner's choice of Dec 17, 2026. It is Issun's
/// IssunInfo, with the parts Nuzzle uses.
/// </summary>
public static class TunerInfo
{
    private static readonly Assembly Assembly = typeof(TunerInfo).Assembly;

    /// <summary>
    /// The version people see, in the About card, such as "2026.12.17-dev".
    /// Two builds of one day share it.
    /// </summary>
    public static string Version { get; } =
        (Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
        .Split('+')[0];

    /// <summary>The short SHA of the commit built, such as "a1b2c3d", or "local" for a build made outside CI.</summary>
    public static string Commit { get; } = Metadata("TunerCommit") ?? "local";

    /// <summary>
    /// The toy log's first line, in the app and in a screenshot, with the
    /// commit that tells two builds of one day apart:
    /// "Nuzzle 2026.12.17-dev (a1b2c3d)".
    /// </summary>
    public static string LogTitle(bool demo) => $"Nuzzle {Version} ({Commit})" + (demo ? ", with a pretend toy" : "");

    private static string? Metadata(string key) =>
        Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value;
}

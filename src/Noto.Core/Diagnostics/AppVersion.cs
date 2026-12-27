using System.Globalization;
using System.Reflection;

namespace Noto.Core.Diagnostics;

/// <summary>
/// Which build of Noto this is, as Settings' About row and a data backup say it (#315). One reading of the assembly's
/// informational version, so the two never disagree. It is a version and nothing else: never a path, a user name or
/// anything from a note (principle 10).
/// </summary>
public static class AppVersion
{
    /// <summary>What is said when an assembly carries no usable version.</summary>
    public const string Unknown = "unknown";

    /// <summary>The informational version of <paramref name="assembly"/>, or <see cref="Unknown"/>.</summary>
    public static string Of(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        return Clean(assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
    }

    /// <summary>
    /// The version of <paramref name="assembly"/> as a person reads it (<see cref="Brief"/>). A build made without a version of
    /// its own says so in its metadata (<c>TestBuild</c>, Noto.Windows.csproj); a release is built with one.
    /// </summary>
    public static string BriefOf(Assembly assembly) =>
        Brief(Of(assembly), assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Any(a => a is { Key: "TestBuild", Value: "true" }));

    /// <summary>
    /// <paramref name="version"/> without the commit it was built from: <c>0.4.0</c>. A test build keeps the first seven of
    /// the commit, since its number alone does not tell it from another: <c>1.0.0 (b641e7b)</c>.
    /// </summary>
    public static string Brief(string version, bool testBuild)
    {
        string[] parts = Clean(version).Split('+', 2);

        return testBuild && parts is [_, { Length: > 0 } commit] ? $"{parts[0]} ({commit[..Math.Min(commit.Length, 7)]})" : parts[0];
    }

    /// <summary>
    /// <paramref name="raw"/> as a version to show: trimmed, and <see cref="Unknown"/> when it is empty or holds a
    /// directory separator, so a path can never reach a screen, a clipboard or a backup through it.
    /// </summary>
    public static string Clean(string? raw)
    {
        string version = raw?.Trim() ?? string.Empty;

        return version.Length == 0 || version.AsSpan().IndexOfAny('/', '\\') >= 0 ? Unknown : version;
    }

    /// <summary>The one line Copy version puts on the clipboard: <c>Noto &lt;version&gt;, Windows &lt;build&gt;</c>.</summary>
    /// <param name="version">The version, from <see cref="Of"/>.</param>
    /// <param name="windows">Windows' own version, such as <c>10.0.26300</c>.</param>
    public static string Line(string version, string windows) =>
        string.Create(CultureInfo.InvariantCulture, $"Noto {Clean(version)}, Windows {windows}");
}

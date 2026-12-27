using System.Text;

namespace Noto.Setup;

/// <summary>What the installer was started with: its own few choices, and the command line Velopack's Setup gets.</summary>
public sealed class SetupArguments
{
    private SetupArguments(bool silent, string? installFolder, string passed)
    {
        IsSilent = silent;
        InstallFolder = installFolder;
        Passed = passed;
    }

    /// <summary>No window: an administrator's script, or the install check.</summary>
    public bool IsSilent { get; }

    /// <summary>Where <c>--installto</c> says to install, or null for the usual place.</summary>
    public string? InstallFolder { get; }

    /// <summary>
    /// The command line for Velopack's Setup: every argument given, and always <c>--silent</c>, because this window is the only
    /// one shown. Silent, it never starts Noto either (Velopack 1.2.161).
    /// </summary>
    public string Passed { get; }

    public static SetupArguments Parse(IReadOnlyList<string> arguments)
    {
        bool silent = false;
        string? folder = null;
        var passed = new StringBuilder();

        for (int i = 0; i < arguments.Count; i++)
        {
            string argument = arguments[i];
            silent |= argument is "--silent" or "-s";

            if (argument is "--installto" or "-t" && i + 1 < arguments.Count)
            {
                folder = arguments[i + 1];
            }

            Append(passed, argument);
        }

        if (!silent)
        {
            Append(passed, "--silent");
        }

        return new SetupArguments(silent, folder, passed.ToString());
    }

    /// <summary>One argument as Windows' own rules read it back: quoted when it has to be, backslashes before a quote doubled.</summary>
    private static void Append(StringBuilder line, string argument)
    {
        if (line.Length > 0)
        {
            _ = line.Append(' ');
        }

        if (argument.Length > 0 && argument.IndexOfAny([' ', '\t', '"']) < 0)
        {
            _ = line.Append(argument);
            return;
        }

        _ = line.Append('"');
        int slashes = 0;

        foreach (char c in argument)
        {
            if (c == '\\')
            {
                slashes++;
                continue;
            }

            _ = line.Append('\\', c == '"' ? (slashes * 2) + 1 : slashes).Append(c);
            slashes = 0;
        }

        _ = line.Append('\\', slashes * 2).Append('"');
    }
}

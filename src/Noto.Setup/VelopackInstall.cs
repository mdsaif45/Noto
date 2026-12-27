using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace Noto.Setup;

/// <summary>
/// One install by Velopack's Setup, which this file carries: written to a folder of its own, run silently, and removed. What
/// an install, an upgrade and an uninstall do is Velopack's (ADR-008); nothing here writes to where Noto or its notes are.
/// </summary>
internal sealed class VelopackInstall
{
    private const string Payload = "VelopackSetup";

    private readonly SetupArguments _arguments;
    private readonly DateTime _started = DateTime.UtcNow;

    public VelopackInstall(SetupArguments arguments)
    {
        _arguments = arguments;
        Folder = arguments.InstallFolder ?? Under(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Metadata("PackId") ?? "Noto.App");
    }

    /// <summary>How much an install writes, as the release script measured it; 0 when it is not known.</summary>
    public static long ExpectedBytes => long.TryParse(Metadata("InstallBytes"), NumberStyles.None, CultureInfo.InvariantCulture, out long bytes) ? bytes : 0;

    /// <summary>Where Noto is installed.</summary>
    public string Folder { get; }

    /// <summary>What to start once it is installed: what the Start menu's shortcut starts.</summary>
    public string Executable => Under(Folder, @"current\Noto.exe");

    /// <summary>Installs, and returns Velopack's exit code: 0 when Noto is installed. Blocks; not for the window's own thread.</summary>
    public int Run()
    {
        string work = Under(Path.GetTempPath(), "Noto.Setup-" + Guid.NewGuid().ToString("N"));

        try
        {
            using Stream payload = typeof(VelopackInstall).Assembly.GetManifestResourceStream(Payload) ?? throw new FileNotFoundException("This build carries no installer.");
            _ = Directory.CreateDirectory(work);
            string setup = Under(work, "Noto.App-win-Setup.exe");

            using (FileStream file = File.Create(setup))
            {
                payload.CopyTo(file);
            }

            using Process process = Process.Start(new ProcessStartInfo(setup, _arguments.Passed) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = work })
                ?? throw new InvalidOperationException("The installer did not start.");
            process.WaitForExit();

            // Its word and the fact: an install that says it succeeded has left a Noto to start.
            return process.ExitCode != 0 ? process.ExitCode : File.Exists(Executable) ? 0 : 1;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
        {
            Trace.WriteLine($"Noto.Setup failed: {failure.GetType().Name}");
            return 1;
        }
        finally
        {
            Remove(work);
        }
    }

    /// <summary>What this install has written so far. An older Noto's files are not counted: they were made before it.</summary>
    public long WrittenBytes()
    {
        try
        {
            return new DirectoryInfo(Folder).EnumerateFiles("*", SearchOption.AllDirectories).Where(f => f.CreationTimeUtc >= _started).Sum(f => f.Length);
        }
        catch (Exception gone) when (gone is IOException or UnauthorizedAccessException)
        {
            // The folder is not there yet, or is being replaced: nothing to say this time.
            return 0;
        }
    }

    /// <summary>Always inside <paramref name="folder"/>: .NET Framework has no Path.Join, and Path.Combine drops the folder before a rooted name.</summary>
    private static string Under(string folder, string name) => folder.TrimEnd('\\') + '\\' + name;

    private static string? Metadata(string key) =>
        typeof(VelopackInstall).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value;

    private static void Remove(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception held) when (held is IOException or UnauthorizedAccessException)
        {
            // Windows clears its temporary folder itself.
            Trace.WriteLine($"Noto.Setup left {folder}");
        }
    }
}

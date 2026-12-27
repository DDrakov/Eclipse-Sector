using System.Diagnostics;

namespace Content.RoleEditor.Sources;

/// <summary>
/// Opens a source file in the developer's editor.
/// </summary>
public static class SourceLauncher
{
    /// <summary>
    /// Opens the exact line in VS Code, or the file in its default program when VS Code isn't available.
    /// </summary>
    public static void Open(SourceLocation location, ISawmill sawmill)
    {
        var target = $"{location.FullPath}:{location.Line}";

        // On Windows "code" is a script, which only the command prompt can start.
        var info = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd") { ArgumentList = { "/c", "code", "--goto", target } }
            : new ProcessStartInfo("code") { ArgumentList = { "--goto", target } };
        info.CreateNoWindow = true;

        try
        {
            var process = Process.Start(info);
            if (process == null)
            {
                OpenDefault(location, sawmill);
                return;
            }

            process.Exited += (_, _) =>
            {
                if (process.ExitCode != 0)
                    OpenDefault(location, sawmill);

                process.Dispose();
            };
            process.EnableRaisingEvents = true;
        }
        catch (Exception e)
        {
            sawmill.Debug($"VS Code did not start: {e.Message}");
            OpenDefault(location, sawmill);
        }
    }

    private static void OpenDefault(SourceLocation location, ISawmill sawmill)
    {
        try
        {
            Process.Start(new ProcessStartInfo(location.FullPath) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e)
        {
            sawmill.Error($"Could not open {location}: {e.Message}");
        }
    }
}

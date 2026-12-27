using Robust.Client;

namespace Content.RoleEditor;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        ContentStart.StartLibrary(args, new GameControllerOptions
        {
            // Developer tool that works on source files on disk, never shipped to players.
            Sandboxing = false,
            ContentModulePrefix = "Content.",
            ContentBuildDirectory = "Content.RoleEditor",
            DefaultWindowTitle = "Eclipse Role Editor",
            UserDataDirectoryName = "Space Station 14",
            ConfigFileName = "role_editor.toml",
        });
    }
}

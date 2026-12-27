using Content.RoleEditor.UI;
using Robust.Client.Graphics;
using Robust.Client.State;
using Robust.Client.UserInterface;

namespace Content.RoleEditor;

/// <summary>
/// The only screen of the role editor.
/// </summary>
public sealed partial class RoleEditorState : State
{
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    private RoleEditorScreen? _screen;

    protected override void Startup()
    {
        // The client puts the name of a server in front.
        _clyde.SetWindowTitle(Loc.GetString("role-editor-title"));

        _screen = new RoleEditorScreen();
        _ui.StateRoot.AddChild(_screen);
    }

    protected override void Shutdown()
    {
        _screen?.Orphan();
        _screen = null;
    }
}

using JetBrains.Annotations;
using Robust.Client;
using Robust.Client.State;
using Robust.Shared.ContentPack;

namespace Content.RoleEditor;

/// <summary>
/// Starts the client without a server and opens the role editor instead of the main menu.
/// </summary>
[UsedImplicitly]
public sealed partial class EntryPoint : GameClient
{
    [Dependency] private IBaseClient _client = default!;
    [Dependency] private IStateManager _states = default!;

    public override void Init()
    {
        base.Init();
        IoCManager.BuildGraph();
        IoCManager.InjectDependencies(this);
    }

    public override void PostInit()
    {
        base.PostInit();

        // Loadout checks need a local session and the preview needs entity systems, single player gives both.
        _client.StartSinglePlayer();
        _states.RequestStateChange<RoleEditorState>();
    }
}

using System.Linq;
using Content.Client.Lobby.UI.Loadouts;
using Content.Shared.Clothing;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.RoleEditor.UI;

public sealed partial class RoleEditorScreen
{
    /// <summary>
    /// Picks made per role, so switching between roles keeps them.
    /// </summary>
    private readonly Dictionary<string, RoleLoadout> _loadouts = new();

    private readonly Dictionary<ProtoId<LoadoutGroupPrototype>, LoadoutGroupContainer> _groups = new();

    /// <summary>
    /// Item icons spawned by the current loadout rows, which the rows don't clean up when rebuilt.
    /// </summary>
    private readonly HashSet<EntityUid> _rowEntities = new();

    private RoleLoadout? _loadout;

    /// <summary>
    /// Loadout checks skip playtime when there is no session, everything else is still checked.
    /// </summary>
    private ICommonSession? LockSession => IgnoreLocksCheck.Pressed ? null : _players.LocalSession;

    private void ClearLoadouts()
    {
        LoadoutBox.RemoveAllChildren();
        NoticeBox.RemoveAllChildren();
        _groups.Clear();
        _loadout = null;
        ReplaceRowEntities(new HashSet<EntityUid>());
    }

    private void RefreshLoadouts(JobPrototype? job)
    {
        ClearLoadouts();
        ResetButton.Disabled = true;

        if (job == null)
            return;

        ProtoId<RoleLoadoutPrototype> loadoutId = LoadoutSystem.GetJobPrototype(job.ID);
        if (!_prototypes.TryIndex(loadoutId, out var role))
        {
            NoticeBox.AddChild(CreateErrorLabel(Loc.GetString("role-editor-no-loadout", ("id", loadoutId.Id))));
            return;
        }

        var isNew = !_loadouts.TryGetValue(job.ID, out var loadout);
        loadout ??= new RoleLoadout(loadoutId);
        _loadouts[job.ID] = loadout;
        _loadout = loadout;
        ResetButton.Disabled = false;
        ValidateLoadout(loadout, isNew);

        var tabs = new VerticalTabContainer { VerticalExpand = true, HorizontalExpand = true };
        LoadoutBox.AddChild(tabs);

        var before = _entities.GetEntities().ToHashSet();
        foreach (var groupId in role.Groups)
        {
            if (!_prototypes.TryIndex(groupId, out var group))
            {
                NoticeBox.AddChild(CreateErrorLabel(Loc.GetString("role-editor-missing-group", ("id", groupId.Id))));
                continue;
            }

            var title = Loc.GetString(group.Name);
            if (group.Hidden)
                title = Loc.GetString("role-editor-hidden-suffix", ("name", title));

            try
            {
                var container = new LoadoutGroupContainer(_profile, loadout, group, LockSession!, IoCManager.Instance!);
                container.OnLoadoutPressed += id => ChangeLoadout(groupId, id, true);
                container.OnLoadoutUnpressed += id => ChangeLoadout(groupId, id, false);
                _groups[groupId] = container;
                tabs.AddTab(container, title);
            }
            catch (Exception e)
            {
                // Bad prototypes crash the real loadout window. Finding those is this tool's job, so report and go on.
                ReportGroupError(groupId, e);
            }
        }

        ReplaceRowEntities(EntitiesSince(before));
    }

    private void ChangeLoadout(ProtoId<LoadoutGroupPrototype> group, ProtoId<LoadoutPrototype> item, bool add)
    {
        if (_loadout is not { } loadout)
            return;

        NoticeBox.RemoveAllChildren();

        if (add)
            loadout.AddLoadout(group, item, _prototypes);
        else
            loadout.RemoveLoadout(group, item, _prototypes);

        ValidateLoadout(loadout, false);

        // Every group is refreshed because points and limits can lock items in the others.
        var before = _entities.GetEntities().ToHashSet();
        foreach (var (groupId, container) in _groups)
        {
            try
            {
                container.RefreshLoadouts(_profile, loadout, LockSession!, IoCManager.Instance!);
            }
            catch (Exception e)
            {
                ReportGroupError(groupId, e);
            }
        }

        ReplaceRowEntities(EntitiesSince(before));
        RefreshPreview();
    }

    private void ResetLoadout()
    {
        if (_selectedJob is not { } job)
            return;

        _loadouts.Remove(job.Id);
        RefreshRole();
    }

    /// <summary>
    /// Applies the same defaults and rules the server does, so the preview only shows what a player can spawn with.
    /// </summary>
    private void ValidateLoadout(RoleLoadout loadout, bool reset)
    {
        try
        {
            Validate(LockSession);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Loadout {loadout.Role} failed validation: {e}");
            NoticeBox.AddChild(CreateErrorLabel(Loc.GetString("role-editor-loadout-error", ("error", e.Message))));

            // Requirements are the only checks that need a session, so this gets a usable loadout to show.
            Validate(null);
        }

        return;

        void Validate(ICommonSession? session)
        {
            if (reset)
                loadout.SetDefault(_profile, session, _prototypes, force: true);

            loadout.EnsureValid(_profile, session, IoCManager.Instance!);
        }
    }

    private void ReportGroupError(ProtoId<LoadoutGroupPrototype> group, Exception e)
    {
        _sawmill.Error($"Loadout group {group} could not be shown: {e}");
        NoticeBox.AddChild(CreateErrorLabel(
            Loc.GetString("role-editor-group-error", ("id", group.Id), ("error", e.Message))));
    }

    private HashSet<EntityUid> EntitiesSince(HashSet<EntityUid> before)
    {
        return _entities.GetEntities().Where(uid => !before.Contains(uid)).ToHashSet();
    }

    private void ReplaceRowEntities(HashSet<EntityUid> entities)
    {
        foreach (var uid in _rowEntities)
        {
            if (_entities.EntityExists(uid))
                _entities.DeleteEntity(uid);
        }

        _rowEntities.Clear();
        _rowEntities.UnionWith(entities);
    }
}

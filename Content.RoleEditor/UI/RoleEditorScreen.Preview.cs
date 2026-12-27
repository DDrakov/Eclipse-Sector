using System.Linq;
using System.Numerics;
using Content.Client._Eclipse.Stylesheets;
using Content.Client.Humanoid;
using Content.Client.Inventory;
using Content.Shared._Eclipse.Roles;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Roles;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.RoleEditor.UI;

public sealed partial class RoleEditorScreen
{
    private static readonly Direction[] PreviewDirections =
    [
        Direction.South,
        Direction.East,
        Direction.North,
        Direction.West,
    ];

    private EntityUid? _dummy;
    private int _direction;

    /// <summary>
    /// Gear shown on top of the role's own, while picking an item to add.
    /// </summary>
    private IEquipmentLoadout? _highlight;

    private void Rotate(int steps)
    {
        _direction = (_direction + steps + PreviewDirections.Length) % PreviewDirections.Length;
        PreviewSprite.OverrideDirection = PreviewDirections[_direction];
    }

    private void UpdateZoom()
    {
        PreviewSprite.Scale = new Vector2(ZoomSlider.Value, ZoomSlider.Value);
    }

    private void ClearPreview()
    {
        PreviewSprite.SetEntity(null);
        GearList.RemoveAllChildren();
        _data.Gear = new List<ResolvedGearItem>();

        if (_entities.EntityExists(_dummy))
            _entities.DeleteEntity(_dummy);

        _dummy = null;
    }

    /// <summary>
    /// Respawns the preview character and dresses it in the order the server does.
    /// </summary>
    private void RefreshPreview()
    {
        ClearPreview();

        _prototypes.TryIndex(_selectedJob, out var job);

        // Roles like borgs bring their own body, so species and gear don't apply.
        if ((job?.JobPreviewEntity ?? job?.JobEntity) is { } body)
        {
            _dummy = _entities.SpawnEntity(body, MapCoordinates.Nullspace);
            PreviewSprite.SetEntity(_dummy);
            AddGearNote("role-editor-own-body");
            return;
        }

        if (!_prototypes.TryIndex(_profile.Species, out var species))
            return;

        var dummy = _entities.SpawnEntity(species.DollPrototype, MapCoordinates.Nullspace);
        _dummy = dummy;
        _entities.System<HumanoidAppearanceSystem>().LoadProfile(dummy, _profile);

        if (job != null)
            DressDummy(dummy, job);

        PreviewSprite.SetEntity(dummy);
    }

    private void DressDummy(EntityUid dummy, JobPrototype job)
    {
        var inventory = _entities.System<ClientInventorySystem>();
        var hands = _entities.System<SharedHandsSystem>();

        if (!inventory.TryGetSlots(dummy, out var slots))
            return;

        _data.Slots = slots;
        var gear = RoleGearResolver.Resolve(job, _loadout, slots.Select(s => s.Name), _prototypes);
        _data.Gear = gear;
        if (_highlight != null)
            gear = AddHighlight(gear, _highlight);

        if (gear.Count == 0)
        {
            AddGearNote("role-editor-no-gear");
            return;
        }

        foreach (var item in gear)
        {
            if (!_prototypes.TryIndex(item.Item, out var proto))
            {
                GearList.AddChild(CreateErrorLabel(
                    Loc.GetString("role-editor-missing-item", ("id", item.Item.Id), ("source", item.Source))));
                continue;
            }

            if (ClothesCheck.Pressed)
                EquipItem(dummy, item, inventory, hands);

            AddGearRow(item, proto);
        }
    }

    private void HighlightGear(IEquipmentLoadout? gear)
    {
        if (_highlight == gear)
            return;

        _highlight = gear;
        RefreshPreview();
    }

    /// <summary>
    /// Puts the highlighted items first and leaves out whatever they replace.
    /// </summary>
    private static List<ResolvedGearItem> AddHighlight(List<ResolvedGearItem> gear, IEquipmentLoadout highlight)
    {
        var result = new List<ResolvedGearItem>();
        foreach (var (slot, item) in highlight.Equipment)
        {
            result.Add(new ResolvedGearItem(slot, item, string.Empty, GearPlacement.Worn));
        }

        foreach (var item in highlight.Inhand)
        {
            result.Add(new ResolvedGearItem(string.Empty, item, string.Empty, GearPlacement.InHand));
        }

        result.AddRange(gear.Where(i => i.Placement != GearPlacement.Worn || !highlight.Equipment.ContainsKey(i.Slot)));
        return result;
    }

    private void EquipItem(
        EntityUid dummy,
        ResolvedGearItem item,
        ClientInventorySystem inventory,
        SharedHandsSystem hands)
    {
        if (item.Placement is not (GearPlacement.Worn or GearPlacement.InHand))
            return;

        var uid = _entities.SpawnEntity(item.Item, MapCoordinates.Nullspace);
        var equipped = item.Placement == GearPlacement.Worn
            ? inventory.TryEquip(dummy, uid, item.Slot, silent: true, force: true)
            : hands.TryGetEmptyHand(dummy, out var hand)
              && hands.TryPickup(dummy, uid, hand, checkActionBlocker: false, animate: false);

        if (equipped)
            return;

        _sawmill.Warning($"Could not put {item.Item} from {item.Source} on the preview character");
        _entities.DeleteEntity(uid);
    }

    private void AddGearRow(ResolvedGearItem item, EntityPrototype proto)
    {
        var text = item.Placement switch
        {
            GearPlacement.Worn => "role-editor-gear-worn",
            GearPlacement.SlotTaken => "role-editor-gear-slot-taken",
            GearPlacement.NoSlot => "role-editor-gear-no-slot",
            GearPlacement.InHand => "role-editor-gear-in-hand",
            _ => "role-editor-gear-stored",
        };

        var lost = item.Placement is GearPlacement.SlotTaken or GearPlacement.NoSlot;
        GearList.AddChild(new Label
        {
            Text = Loc.GetString(text, ("slot", item.Slot), ("item", proto.Name)),
            ToolTip = Loc.GetString("role-editor-gear-tooltip", ("id", proto.ID), ("source", item.Source)),
            MouseFilter = MouseFilterMode.Stop,
            ClipText = true,
            FontColorOverride = lost ? EclipsePalette.DangerOnDark : EclipsePalette.Aluminium200,
        });
    }

    private void AddGearNote(string key)
    {
        var note = new RichTextLabel();
        note.SetMessage(Loc.GetString(key));
        GearList.AddChild(note);
    }
}

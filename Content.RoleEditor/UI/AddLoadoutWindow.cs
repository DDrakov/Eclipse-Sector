using System.Linq;
using System.Numerics;
using Content.Client._Eclipse.Stylesheets;
using Content.RoleEditor.Editing;
using Content.Shared._Eclipse.Roles;
using Content.Shared.Clothing;
using Content.Shared.Clothing.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Content.Shared.Storage;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Prototypes;

namespace Content.RoleEditor.UI;

/// <summary>
/// Picks an existing loadout or any item in the game to add to a role, and shows it on the character.
/// </summary>
public sealed class AddLoadoutWindow : DefaultWindow
{
    /// <summary>
    /// The largest item size that fits in a pocket, the same as in the inventory system.
    /// </summary>
    private static readonly ProtoId<ItemSizePrototype> PocketSize = "Small";

    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    private readonly RoleEditorData _data;
    private readonly JobPrototype _job;
    private readonly LoadoutGroupPrototype? _group;
    private readonly Action<LoadoutChoice> _onAdd;

    private readonly PickerList _list = new();
    private readonly CheckBox _anyItem;
    private readonly BoxContainer _details;
    private readonly BoxContainer _notes;
    private readonly Button _add;

    /// <summary>
    /// The picked loadout, or null while an item is picked.
    /// </summary>
    private LoadoutPrototype? _loadout;

    private EntityPrototype? _item;

    private readonly List<(LoadoutPlace Place, string Slot)> _places = new();
    private int _place;

    private string _id = string.Empty;
    private string _price = "0";
    private string _hours = "0";
    private int _lockTarget;
    private readonly List<PlaytimeTarget> _lockTargets = new();
    private readonly List<string> _species = new();
    private int _sex;
    private readonly Sex[] _sexes = Enum.GetValues<Sex>();

    private string _groupName = string.Empty;
    private string _groupMin = "0";
    private string _groupMax = "1";

    /// <param name="data">What the window shares with the tabs.</param>
    /// <param name="job">The role that gets the item.</param>
    /// <param name="group">The group it goes in, or null to make a new one.</param>
    /// <param name="onAdd">Gets the choice.</param>
    public AddLoadoutWindow(
        RoleEditorData data,
        JobPrototype job,
        LoadoutGroupPrototype? group,
        Action<LoadoutChoice> onAdd)
    {
        IoCManager.InjectDependencies(this);

        _data = data;
        _job = job;
        _group = group;
        _onAdd = onAdd;

        Title = group == null
            ? Loc.GetString("role-editor-add-item-new-group-title", ("role", job.LocalizedName))
            : Loc.GetString("role-editor-add-item-title", ("group", group.ID));
        SetSize = new Vector2(900, 600);

        AddLockTargets();

        _anyItem = new CheckBox
        {
            Text = Loc.GetString("role-editor-add-item-any"),
            ToolTip = Loc.GetString("role-editor-add-item-any-tooltip"),
        };
        _anyItem.OnToggled += _ => RefreshOptions();
        _list.OnPicked += Pick;

        var left = CreateColumn();
        left.AddChild(_anyItem);
        left.AddChild(_list);

        _details = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 4,
            HorizontalExpand = true,
        };
        _notes = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, HorizontalExpand = true };

        var details = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false };
        details.AddChild(_details);

        // Below the fields, so a problem is always in view next to the button it disables.
        var notes = new ScrollContainer { SetHeight = 150, HScrollEnabled = false };
        notes.AddChild(_notes);

        _add = new Button { Text = Loc.GetString("role-editor-add-item-confirm") };
        _add.OnPressed += _ => Confirm();

        var right = CreateColumn();
        right.AddChild(details);
        right.AddChild(notes);
        right.AddChild(_add);

        var content = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 10,
        };
        content.AddChild(left);
        content.AddChild(right);
        Contents.AddChild(content);

        OnClose += () =>
        {
            if (_data.RoleWindow == this)
                _data.RoleWindow = null;
            _data.Highlight(null);
        };

        RefreshOptions();
        RefreshDetails();
    }

    private static BoxContainer CreateColumn()
    {
        return new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 6,
            HorizontalExpand = true,
            SizeFlagsStretchRatio = 1,
        };
    }

    #region Picking

    private void RefreshOptions()
    {
        if (_anyItem.Pressed)
        {
            _list.SetOptions(_prototypes.EnumeratePrototypes<EntityPrototype>()
                .Where(e => !e.Abstract && e.HasComp<ItemComponent>(_factory))
                .Select(e => new PickerOption(e.ID, e.Name)));
            return;
        }

        var names = _entities.System<LoadoutSystem>();
        _list.SetOptions(_prototypes.EnumeratePrototypes<LoadoutPrototype>()
            .Where(l => _group == null || !_group.Loadouts.Contains(l.ID))
            .Select(l => new PickerOption(l.ID, GetSearchName(l, names.GetName(l)))));
    }

    /// <summary>
    /// The name of a loadout with its slots, so it can be found by either.
    /// </summary>
    private string GetSearchName(LoadoutPrototype loadout, string name)
    {
        var slots = _data.Audit.GetGear(loadout)
            .SelectMany(g => g.Equipment.Keys.Concat(g.Storage.Keys))
            .Distinct()
            .ToList();
        return slots.Count == 0 ? name : $"{name}, {string.Join(", ", slots)}";
    }

    private void Pick(string id)
    {
        if (_anyItem.Pressed)
        {
            _loadout = null;
            _item = _prototypes.Index<EntityPrototype>(id);
            FindPlaces(_item);
            _id = GetFreeId("loadout",
                NewPrototypeText.ToId(_job.LocalizedName) + GetItemId(_item));
        }
        else
        {
            PickLoadout(id);
            return;
        }

        RefreshDetails();
    }

    private void PickLoadout(string id)
    {
        _item = null;
        _loadout = _prototypes.Index<LoadoutPrototype>(id);
        RefreshDetails();
    }

    private static string GetItemId(EntityPrototype item)
    {
        var id = NewPrototypeText.ToId(item.Name);
        return id.Length > 0 ? id : item.ID;
    }

    private string GetFreeId(string kind, string id)
    {
        var free = id;
        for (var i = 2; _data.Session.FindPrototype(kind, free) != null; i++)
        {
            free = $"{id}{i}";
        }

        return free;
    }

    /// <summary>
    /// Lists where an item can go: slots it is made for first, then pockets, hands and worn bags.
    /// </summary>
    private void FindPlaces(EntityPrototype item)
    {
        _places.Clear();
        _place = 0;

        var fits = item.TryComp<ClothingComponent>(out var clothing, _factory) ? clothing.Slots : SlotFlags.NONE;
        _places.AddRange(_data.Slots
            .Where(s => s.SlotFlags != SlotFlags.NONE && fits.HasFlag(s.SlotFlags))
            .Select(s => (LoadoutPlace.Worn, s.Name)));

        if (GetSize(item) is { } size && size <= _prototypes.Index(PocketSize))
        {
            _places.AddRange(_data.Slots
                .Where(s => s.SlotFlags.HasFlag(SlotFlags.POCKET))
                .Select(s => (LoadoutPlace.Worn, s.Name))
                .Where(p => !_places.Contains(p))
                .ToList());
        }

        _places.Add((LoadoutPlace.Hand, string.Empty));
        _places.AddRange(_data.Gear
            .Where(g => g.Placement == GearPlacement.Worn && GetBag(g.Slot) != null)
            .Select(g => (LoadoutPlace.Stored, g.Slot)));
    }

    #endregion

    #region Details

    private void RefreshDetails()
    {
        _details.RemoveAllChildren();

        if (_loadout != null)
            AddLoadoutDetails(_loadout);
        else if (_item != null)
            AddItemDetails(_item);
        else
            _details.AddText(Loc.GetString("role-editor-add-item-hint"), EclipsePalette.Aluminium400);

        if (_group == null && (_loadout != null || _item != null))
            AddGroupDetails();

        RefreshNotes();
    }

    private void AddLoadoutDetails(LoadoutPrototype loadout)
    {
        _details.AddHeader("role-editor-add-item-loadout");
        _details.AddDetail(Loc.GetString("role-editor-add-item-id"), loadout.ID);

        foreach (var gear in _data.Audit.GetGear(loadout))
        {
            foreach (var (slot, item) in gear.Equipment)
            {
                _details.AddDetail(slot, GetName(item));
            }

            foreach (var item in gear.Inhand)
            {
                _details.AddDetail(Loc.GetString("role-editor-slot-hand"), GetName(item));
            }

            foreach (var (slot, items) in gear.Storage)
            {
                _details.AddDetail(Loc.GetString("role-editor-slot-stored", ("slot", slot)),
                    string.Join(", ", items.Select(i => GetName(i))));
            }
        }

        foreach (var requirement in _data.Audit.GetRequirements(loadout))
        {
            _details.AddDetail(Loc.GetString("role-editor-add-item-lock"),
                RequirementDescriber.Describe(requirement, _prototypes));
        }
    }

    private void AddItemDetails(EntityPrototype item)
    {
        _details.AddHeader("role-editor-add-item-new");
        _details.AddDetail(Loc.GetString("role-editor-add-item-item"),
            Loc.GetString("role-editor-item", ("name", item.Name), ("id", item.ID)));

        AddChoice("role-editor-add-item-place", _places.Select(GetPlaceName), _place, i => _place = i);
        AddField("role-editor-add-item-id", _id, text => _id = text.Trim());
        AddField("role-editor-add-item-price", _price, text => _price = text);
        AddField("role-editor-add-item-hours", _hours, text => _hours = text);
        AddChoice("role-editor-add-item-hours-in", _lockTargets.Select(t => t.Name), _lockTarget, i => _lockTarget = i);
        AddChoice("role-editor-sex",
            _sexes.Select(s => Loc.GetString($"role-editor-sex-{s.ToString().ToLowerInvariant()}"))
                .Prepend(Loc.GetString("role-editor-add-item-everyone")),
            _sex,
            i => _sex = i);

        foreach (var species in _species)
        {
            _details.AddActions(Loc.GetString("role-editor-add-item-species", ("species", GetSpeciesName(species))),
                ("role-editor-remove",
                    () =>
                    {
                        _species.Remove(species);
                        RefreshDetails();
                    }));
        }

        _details.AddActions(_species.Count == 0 ? Loc.GetString("role-editor-add-item-species-all") : string.Empty,
            ("role-editor-add-item-add-species",
                () => PickerWindow.Show("role-editor-add-item-add-species",
                    _prototypes.EnumeratePrototypes<SpeciesPrototype>()
                        .Where(s => !_species.Contains(s.ID))
                        .Select(s => new PickerOption(s.ID, Loc.GetString(s.Name))),
                    id =>
                    {
                        _species.Add(id);
                        RefreshDetails();
                    })));
    }

    private void AddGroupDetails()
    {
        _details.AddHeader("role-editor-add-item-group");
        AddField("role-editor-add-item-group-name", _groupName, text => _groupName = text.Trim());
        AddField("role-editor-group-min", _groupMin, text => _groupMin = text);
        AddField("role-editor-group-max", _groupMax, text => _groupMax = text);
    }

    private void AddField(string key, string value, Action<string> onChanged)
    {
        var edit = new LineEdit { Text = value, HorizontalExpand = true };
        edit.OnTextChanged += args =>
        {
            onChanged(args.Text);
            RefreshNotes();
        };
        _details.AddLabeled(key, edit);
    }

    private void AddChoice(string key, IEnumerable<string> names, int selected, Action<int> onChanged)
    {
        var button = new OptionButton { HorizontalExpand = true };
        foreach (var name in names)
        {
            button.AddItem(name);
        }

        button.SelectId(selected);
        button.OnItemSelected += args =>
        {
            button.SelectId(args.Id);
            onChanged(args.Id);
            RefreshNotes();
        };
        _details.AddLabeled(key, button);
    }

    private void AddLockTargets()
    {
        _lockTargets.Add(new PlaytimeTarget(Loc.GetString("role-editor-add-item-hours-total"),
            nameof(OverallPlaytimeRequirement),
            null));
        _lockTargets.Add(new PlaytimeTarget(_job.LocalizedName,
            nameof(RoleTimeRequirement),
            $"role: {_job.PlayTimeTracker.Id}"));
        _lockTargets.AddRange(_prototypes.EnumeratePrototypes<DepartmentPrototype>()
            .Where(d => d.Roles.Any(r => _prototypes.HasIndex(r)))
            .Select(d => new PlaytimeTarget(
                Loc.GetString("role-editor-add-item-hours-department", ("department", Loc.GetString(d.Name))),
                nameof(DepartmentTimeRequirement),
                $"department: {d.ID}"))
            .OrderBy(t => t.Name, StringComparer.CurrentCulture));
    }

    private string GetPlaceName((LoadoutPlace Place, string Slot) place)
    {
        return place.Place switch
        {
            LoadoutPlace.Hand => Loc.GetString("role-editor-slot-hand"),
            LoadoutPlace.Stored => Loc.GetString("role-editor-slot-stored", ("slot", place.Slot)),
            _ => place.Slot,
        };
    }

    private string GetName(EntProtoId id)
    {
        return _prototypes.TryIndex(id, out var proto) ? proto.Name : id.Id;
    }

    private string GetSpeciesName(string id)
    {
        return _prototypes.TryIndex<SpeciesPrototype>(id, out var species) ? Loc.GetString(species.Name) : id;
    }

    #endregion

    #region Checks

    /// <summary>
    /// Shows the choice on the character along with everything that is or may be wrong with it.
    /// </summary>
    private void RefreshNotes()
    {
        _notes.RemoveAllChildren();
        _add.Disabled = true;

        var gear = GetGear();
        _data.Highlight(gear.FirstOrDefault(g => g.Equipment.Count > 0 || g.Inhand.Count > 0));
        if (gear.Count == 0)
            return;

        var problem = GetProblem();
        if (problem != null)
            _notes.AddText(problem, EclipsePalette.DangerOnDark);
        _add.Disabled = problem != null;

        foreach (var warning in gear.SelectMany(GetWarnings).Distinct())
        {
            _notes.AddText(warning, EclipsePalette.PhosphorHot);
        }

        if (_group is { Hidden: true })
            _notes.AddText(Loc.GetString("role-editor-add-item-hidden"), EclipsePalette.PhosphorHot);

        if (_item != null)
            AddItemNotes(_item);

        var price = _loadout?.Price ?? (int.TryParse(_price, out var typed) ? typed : 0);
        if (price > 0)
            _notes.AddText(Loc.GetString("role-editor-add-item-priced", ("price", price)), EclipsePalette.PhosphorHot);
    }

    /// <summary>
    /// The gear of the choice, or nothing when there is none yet.
    /// </summary>
    private List<IEquipmentLoadout> GetGear()
    {
        if (_loadout != null)
            return _data.Audit.GetGear(_loadout).ToList();

        if (_item == null)
            return [];

        var (place, slot) = _places[_place];
        var gear = new LoadoutPrototype();
        switch (place)
        {
            case LoadoutPlace.Worn:
                gear.Equipment[slot] = _item.ID;
                break;

            case LoadoutPlace.Hand:
                gear.Inhand.Add(_item.ID);
                break;

            case LoadoutPlace.Stored:
                gear.Storage[slot] = [_item.ID];
                break;
        }

        return [gear];
    }

    /// <summary>
    /// What stops the choice from being added, or null when nothing does.
    /// </summary>
    private string? GetProblem()
    {
        if (_item != null)
        {
            if (!NewPrototypeText.IsValidId(_id))
                return Loc.GetString("role-editor-add-item-id-invalid");
            if (_data.Session.FindPrototype("loadout", _id) != null)
                return Loc.GetString("role-editor-add-item-id-taken", ("id", _id));
            if (!int.TryParse(_price, out var price) || price < 0)
                return Loc.GetString("role-editor-add-item-price-invalid");
            if (!NewPrototypeText.TryGetTime(_hours, out _, out _))
                return Loc.GetString("role-editor-requirement-hours-invalid");
        }

        if (_group != null)
            return null;

        if (NewPrototypeText.ToId(_groupName).Length == 0)
            return Loc.GetString("role-editor-add-item-group-name-missing");
        if (!int.TryParse(_groupMin, out var min) || !int.TryParse(_groupMax, out var max) || min < 0 || max < min)
            return Loc.GetString("role-editor-group-limits");
        if (min > 0 && _hours.Trim() != "0" && _item != null)
            return Loc.GetString("role-editor-add-item-group-locked");

        return null;
    }

    private IEnumerable<string> GetWarnings(IEquipmentLoadout gear)
    {
        foreach (var slot in gear.Equipment.Keys)
        {
            if (_data.Slots.All(s => s.Name != slot))
                yield return Loc.GetString("role-editor-add-item-no-slot", ("slot", slot));

            foreach (var group in GetGroupsUsing(slot))
            {
                yield return Loc.GetString("role-editor-add-item-group-slot", ("group", group), ("slot", slot));
            }

            if (_prototypes.TryIndex(_job.StartingGear, out var starting)
                && starting.Equipment.TryGetValue(slot, out var replaced)
                && !string.IsNullOrEmpty(replaced.Id))
            {
                yield return Loc.GetString("role-editor-add-item-replaces",
                    ("item", GetName(replaced)),
                    ("slot", slot));
            }
        }

        foreach (var (slot, items) in gear.Storage)
        {
            if (GetBag(slot) is not { } bag)
            {
                yield return Loc.GetString("role-editor-add-item-no-bag", ("slot", slot));
                continue;
            }

            if (!FitsInBag(bag.Bag, bag.Storage, slot, items))
                yield return Loc.GetString("role-editor-add-item-no-space", ("bag", bag.Bag.Name));
        }
    }

    /// <summary>
    /// Warns when an existing loadout does the same, so the repo doesn't get another copy.
    /// </summary>
    private void AddItemNotes(EntityPrototype item)
    {
        var (place, slot) = _places[_place];
        var same = _prototypes.EnumeratePrototypes<LoadoutPrototype>()
            .Where(l => l.StartingGear == null
                        && l.Equipment.Count == (place == LoadoutPlace.Worn ? 1 : 0)
                        && l.Inhand.Count == (place == LoadoutPlace.Hand ? 1 : 0)
                        && l.Storage.Values.Sum(i => i.Count) == (place == LoadoutPlace.Stored ? 1 : 0)
                        && place switch
                        {
                            LoadoutPlace.Worn => l.Equipment.TryGetValue(slot, out var worn) && worn.Id == item.ID,
                            LoadoutPlace.Hand => l.Inhand[0].Id == item.ID,
                            _ => l.Storage.TryGetValue(slot, out var stored) && stored[0].Id == item.ID,
                        })
            .OrderBy(l => l.Effects.Count + l.HideEffects.Count)
            .ThenBy(l => l.Price)
            .ToList();

        if (same.Count == 0)
            return;

        _notes.AddText(Loc.GetString("role-editor-add-item-exists"), EclipsePalette.PhosphorHot);
        foreach (var loadout in same.Where(l => _group == null || !_group.Loadouts.Contains(l.ID)).Take(5))
        {
            _notes.AddActions(loadout.ID, ("role-editor-add-item-use", () => PickLoadout(loadout.ID)));
        }

        if (same.Find(l => _group != null && _group.Loadouts.Contains(l.ID)) is { } offered)
        {
            _notes.AddText(Loc.GetString("role-editor-add-item-offered", ("id", offered.ID)),
                EclipsePalette.PhosphorHot);
        }
    }

    /// <summary>
    /// Ids of the role's other groups with an item for a slot.
    /// </summary>
    private IEnumerable<string> GetGroupsUsing(string slot)
    {
        ProtoId<RoleLoadoutPrototype> roleId = LoadoutSystem.GetJobPrototype(_job.ID);
        if (!_prototypes.TryIndex(roleId, out var role))
            yield break;

        foreach (var id in role.Groups)
        {
            if (id.Id == _group?.ID || !_prototypes.TryIndex(id, out var group))
                continue;

            var uses = _data.Audit.GetLoadouts(group)
                .Any(l => _prototypes.TryIndex(l, out var loadout)
                          && _data.Audit.GetGear(loadout).Any(g => g.Equipment.ContainsKey(slot)));
            if (uses)
                yield return group.ID;
        }
    }

    /// <summary>
    /// The bag the character wears in a slot, or null when there is none.
    /// </summary>
    private (EntityPrototype Bag, StorageComponent Storage)? GetBag(string slot)
    {
        foreach (var gear in _data.Gear)
        {
            if (gear.Placement == GearPlacement.Worn
                && gear.Slot == slot
                && _prototypes.TryIndex(gear.Item, out var bag)
                && bag.TryComp<StorageComponent>(out var storage, _factory))
            {
                return (bag, storage);
            }
        }

        return null;
    }

    /// <summary>
    /// Whether items fit in a bag next to what the role already puts in it.
    /// </summary>
    /// <remarks>
    /// Compares sizes and total space only, so oddly shaped items can still fail to fit in the game.
    /// </remarks>
    private bool FitsInBag(EntityPrototype bag, StorageComponent storage, string slot, List<EntProtoId> items)
    {
        // Without a maximum, a bag takes anything smaller than itself.
        var max = _prototypes.TryIndex(storage.MaxItemSize, out var size) ? size.Weight : GetSize(bag)?.Weight - 1;

        foreach (var id in items)
        {
            if (_prototypes.TryIndex(id, out var item) && GetSize(item)?.Weight > max)
                return false;
        }

        var used = _data.Gear
            .Where(g => g.Placement == GearPlacement.Stored && g.Slot == slot)
            .Select(g => g.Item)
            .Concat(items)
            .Sum(GetArea);
        return used <= storage.Grid.GetArea();
    }

    private ItemSizePrototype? GetSize(EntityPrototype proto)
    {
        return proto.TryComp<ItemComponent>(out var item, _factory) && _prototypes.TryIndex(item.Size, out var size)
            ? size
            : null;
    }

    private int GetArea(EntProtoId id)
    {
        if (!_prototypes.TryIndex(id, out var proto) || !proto.TryComp<ItemComponent>(out var item, _factory))
            return 0;

        return (item.Shape ?? GetSize(proto)?.DefaultShape)?.GetArea() ?? 0;
    }

    #endregion

    private void Confirm()
    {
        if (GetProblem() != null)
            return;

        var choice = new LoadoutChoice(_loadout?.ID ?? _id, CreateLoadout(), CreateGroup());
        Close();
        _onAdd(choice);
    }

    private NewLoadout? CreateLoadout()
    {
        if (_item == null)
            return null;

        var (place, slot) = _places[_place];
        var target = _lockTargets[_lockTarget];
        NewPrototypeText.TryGetTime(_hours, out var seconds, out var note);

        return new NewLoadout(_id, _item.ID, place, slot)
        {
            Price = int.Parse(_price),
            Playtime = seconds == "0" ? null : new PlaytimeLock(target.Type, target.Field, seconds, note),
            Species = _species.ToList(),
            Sex = _sex == 0 ? null : _sexes[_sex - 1].ToString(),
        };
    }

    private NewLoadoutGroup? CreateGroup()
    {
        if (_group != null)
            return null;

        // "Salvager boots" for the Salvager becomes SalvagerBoots, and so does plain "Boots".
        var role = _job.LocalizedName;
        var name = _groupName.StartsWith(role, StringComparison.CurrentCultureIgnoreCase)
            ? _groupName
            : $"{role} {_groupName}";
        var id = GetFreeId("loadoutGroup", NewPrototypeText.ToId(name));

        var key = $"loadout-group-{NewPrototypeText.ToLowerWords(name, '-')}";
        var free = key;
        for (var i = 2; _data.Session.FindText(free) != null; i++)
        {
            free = $"{key}-{i}";
        }

        return new NewLoadoutGroup(id, free, _groupName, int.Parse(_groupMin), int.Parse(_groupMax));
    }

    /// <summary>
    /// What playtime can be counted in.
    /// </summary>
    private readonly record struct PlaytimeTarget(string Name, string Type, string? Field);
}

/// <summary>
/// What was picked in an <see cref="AddLoadoutWindow"/>.
/// </summary>
/// <param name="Id">Id of the loadout to add.</param>
/// <param name="New">The loadout to make first, or null when it exists.</param>
/// <param name="Group">The group to make for it, or null to use an existing one.</param>
public sealed record LoadoutChoice(string Id, NewLoadout? New, NewLoadoutGroup? Group);

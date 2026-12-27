using System.Linq;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared._Eclipse.Roles;

/// <summary>
/// Works out what a role ends up wearing, in the same order the server equips it on spawn.
/// </summary>
/// <remarks>
/// The loadout goes on before the starting gear, so the loadout wins a shared slot. The lobby preview does the opposite.
/// Assumes the character can pay for every selected item.
/// </remarks>
public static class RoleGearResolver
{
    /// <summary>
    /// Lists every item the role tries to equip and where it ends up.
    /// </summary>
    /// <param name="job">The role to resolve.</param>
    /// <param name="loadout">The selected loadout. Without one the server equips nothing, starting gear included.</param>
    /// <param name="slots">Names of the inventory slots the character has.</param>
    /// <param name="prototypes">Used to look up the loadouts and gear.</param>
    public static List<ResolvedGearItem> Resolve(
        JobPrototype job,
        RoleLoadout? loadout,
        IEnumerable<string> slots,
        IPrototypeManager prototypes)
    {
        var result = new List<ResolvedGearItem>();

        // Roles with their own body, such as borgs, skip gear entirely.
        if (job.JobEntity != null || loadout == null || !prototypes.TryIndex(loadout.Role, out var role))
            return result;

        var available = slots.ToHashSet();
        var taken = new HashSet<string>();

        foreach (var (_, selected) in loadout.SelectedLoadouts.OrderBy(x => role.Groups.FindIndex(e => e == x.Key)))
        {
            foreach (var item in selected)
            {
                if (!prototypes.TryIndex(item.Prototype, out var loadoutProto))
                    continue;

                if (prototypes.TryIndex(loadoutProto.StartingGear, out var loadoutGear))
                    AddGear(loadoutGear, loadoutProto.ID, available, taken, result);

                AddGear(loadoutProto, loadoutProto.ID, available, taken, result);
            }
        }

        if (prototypes.TryIndex(job.StartingGear, out var startingGear))
            AddGear(startingGear, startingGear.ID, available, taken, result);

        return result;
    }

    private static void AddGear(
        IEquipmentLoadout gear,
        string source,
        HashSet<string> available,
        HashSet<string> taken,
        List<ResolvedGearItem> result)
    {
        foreach (var (slot, item) in gear.Equipment)
        {
            if (string.IsNullOrEmpty(item.Id))
                continue;

            var placement = GearPlacement.NoSlot;
            if (available.Contains(slot))
                placement = taken.Add(slot) ? GearPlacement.Worn : GearPlacement.SlotTaken;

            result.Add(new ResolvedGearItem(slot, item, source, placement));
        }

        foreach (var item in gear.Inhand)
        {
            result.Add(new ResolvedGearItem(string.Empty, item, source, GearPlacement.InHand));
        }

        foreach (var (slot, items) in gear.Storage)
        {
            // Storage goes into whatever is worn in that slot by now, even if other gear put it there.
            var placement = taken.Contains(slot) ? GearPlacement.Stored : GearPlacement.NoSlot;
            foreach (var item in items)
            {
                result.Add(new ResolvedGearItem(slot, item, source, placement));
            }
        }
    }
}

/// <summary>
/// One item a role tries to equip.
/// </summary>
/// <param name="Slot">The slot it goes in, or the slot of the container it goes in. Empty for held items.</param>
/// <param name="Item">The item's prototype.</param>
/// <param name="Source">Id of the loadout or starting gear that adds it.</param>
/// <param name="Placement">Where the item ends up.</param>
public readonly record struct ResolvedGearItem(
    string Slot,
    EntProtoId Item,
    string Source,
    GearPlacement Placement);

/// <summary>
/// Where an item from a role's gear ends up.
/// </summary>
public enum GearPlacement : byte
{
    /// <summary>
    /// Equipped in its slot.
    /// </summary>
    Worn,

    /// <summary>
    /// Another item already has the slot, so it is not worn.
    /// </summary>
    SlotTaken,

    /// <summary>
    /// The character has no such slot, or nothing worn there to store the item in.
    /// </summary>
    NoSlot,

    /// <summary>
    /// Held in a hand.
    /// </summary>
    InHand,

    /// <summary>
    /// Inside the item worn in its slot.
    /// </summary>
    Stored,
}

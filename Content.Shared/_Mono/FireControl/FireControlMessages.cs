using Content.Shared._Mono.ShipGuns; // Eclipse
using Robust.Shared.Serialization;
using Robust.Shared.Map;
using Content.Shared.Shuttles.BUIStates;

namespace Content.Shared._Mono.FireControl;

[Serializable, NetSerializable]
public sealed class FireControlConsoleUpdateEvent : EntityEventArgs
{
}

[Serializable, NetSerializable]
public sealed class FireControlConsoleBoundInterfaceState : BoundUserInterfaceState
{
    public bool Connected;
    public FireControllableEntry[] FireControllables;
    public NavInterfaceState NavState;

    public FireControlConsoleBoundInterfaceState(bool connected, FireControllableEntry[] fireControllables, NavInterfaceState navState)
    {
        Connected = connected;
        FireControllables = fireControllables;
        NavState = navState;
    }
}

[Serializable, NetSerializable]
public enum FireControlConsoleUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class FireControlConsoleRefreshServerMessage : BoundUserInterfaceMessage
{

}

[Serializable, NetSerializable]
public sealed class FireControlConsoleFireMessage : BoundUserInterfaceMessage
{
    public List<NetEntity> Selected;
    public NetCoordinates Coordinates;
    public FireControlConsoleFireMessage(List<NetEntity> selected, NetCoordinates coordinates)
    {
        Selected = selected;
        Coordinates = coordinates;
    }
}

/// <summary>
/// Event raised when a fire control console wants to fire weapons at specific coordinates.
/// Used for tracking cursor position.
/// </summary>
public sealed class FireControlConsoleFireEvent : EntityEventArgs
{
    /// <summary>
    /// The coordinates of the cursor/firing position
    /// </summary>
    public NetCoordinates Coordinates;

    /// <summary>
    /// The weapons selected to fire
    /// </summary>
    public List<NetEntity> Selected;

    public FireControlConsoleFireEvent(NetCoordinates coordinates, List<NetEntity> selected)
    {
        Coordinates = coordinates;
        Selected = selected;
    }
}

[Serializable, NetSerializable]
public struct FireControllableEntry
{
    /// <summary>
    /// The entity in question
    /// </summary>
    public NetEntity NetEntity;

    /// <summary>
    /// Location of the entity
    /// </summary>
    public NetCoordinates Coordinates;

    /// <summary>
    /// Display name of the entity
    /// </summary>
    public string Name;

    /// <summary>
    /// Current ammunition count.
    /// </summary>
    public int? AmmoCount;

    /// <summary>
    /// Whether this weapon has manual reload.
    /// </summary>
    public bool HasManualReload;

    /// <summary>
    /// Eclipse: the gun's type, sent from the server so the console can build its category filters
    /// even when the gun itself is outside the client's view (out of PVS).
    /// </summary>
    public ShipGunType? GunType;

    /// <summary>
    /// Eclipse: the gun (or its ammo loader) never runs out. Its <see cref="AmmoCount"/> then only counts
    /// physically loaded rounds, usually 0, so the console shows "∞" instead.
    /// </summary>
    public bool InfiniteAmmo;

    /// <summary>
    /// Eclipse: how many shots the gun holds when full (battery guns: shots per full charge). Null if unknown.
    /// </summary>
    public int? MaxAmmo;

    /// <summary>
    /// Eclipse: battery charge, 0 to 1, for guns with an internal battery. Null if the gun has none.
    /// </summary>
    public float? Charge;

    /// <summary>
    /// Eclipse: what the gun's battery is doing right now.
    /// </summary>
    public GunChargeState ChargeState;

    /// <summary>
    /// Eclipse: the gun has no power, so it can't fire (FireControlSystem.CanFire checks the same thing).
    /// </summary>
    public bool Unpowered;

    public FireControllableEntry(NetEntity entity, NetCoordinates coordinates, string name, int? ammoCount = null, bool hasManualReload = false)
    {
        NetEntity = entity;
        Coordinates = coordinates;
        Name = name;
        AmmoCount = ammoCount;
        HasManualReload = hasManualReload;
    }
}

/// <summary>
/// Eclipse: state of a ship gun's internal battery, shown on the gunnery console.
/// </summary>
[Serializable, NetSerializable]
public enum GunChargeState : byte
{
    /// <summary>No battery, or nothing to report.</summary>
    None,
    /// <summary>Battery is full.</summary>
    Full,
    /// <summary>Battery is filling up from ship power.</summary>
    Charging,
    /// <summary>Recharge is paused for a moment after firing.</summary>
    Cooldown,
    /// <summary>No ship power: the battery is draining.</summary>
    NoPower,
}

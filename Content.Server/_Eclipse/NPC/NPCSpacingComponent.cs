namespace Content.Server._Eclipse.NPC;

/// <summary>
/// Gives a steering NPC more personal space from friendly NPCs, so groups stop piling onto one tile.
/// Read by NPC steering separation. Without this component the vanilla values apply: about 0.6 tiles,
/// a weak push, and allies standing still are ignored.
/// </summary>
/// <remarks>
/// Separation only acts while the NPC is steering toward something. It spreads a group out on the move;
/// picking separate firing spots is a later phase.
/// </remarks>
[RegisterComponent]
public sealed partial class NPCSpacingComponent : Component
{
    /// <summary>
    /// Distance in tiles within which friendly NPCs push this one away.
    /// </summary>
    [DataField]
    public float Radius = 1.5f;

    /// <summary>
    /// Strength of the push, 0 to 1. Vanilla separation uses 0.25.
    /// </summary>
    [DataField]
    public float Weight = 0.6f;

    /// <summary>
    /// Also keep away from friendlies that are standing still or moving the other way. Vanilla ignores
    /// them, which is why NPCs pile onto an ally who stopped to shoot.
    /// </summary>
    [DataField]
    public bool IncludeStationary = true;
}

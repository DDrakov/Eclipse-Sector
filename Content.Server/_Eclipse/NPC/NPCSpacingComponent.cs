namespace Content.Server._Eclipse.NPC;

// Keeps NPCs of the same faction spread out.
[RegisterComponent]
public sealed partial class NPCSpacingComponent : Component
{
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

    // Spacing only applies while this blackboard key holds a target.
    [DataField]
    public string TargetKey = "Target";
}

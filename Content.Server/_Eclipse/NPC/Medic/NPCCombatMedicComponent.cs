using Content.Shared.FixedPoint;

namespace Content.Server._Eclipse.NPC.Medic;

// Hybrid combat medic: chems through the Medibot component, plus direct bleed, debuff and fire treatment.
[RegisterComponent, Access(typeof(NPCCombatMedicSystem))]
public sealed partial class NPCCombatMedicComponent : Component
{
    public const float MinTickInterval = 0.5f;

    // Patient search radius in tiles.
    [DataField]
    public float SearchRange = 8f;

    // Wait this long before searching again after finding nobody.
    [DataField]
    public float SearchInterval = 2f;

    [ViewVariables]
    public TimeSpan NextSearch;

    // Must stay within this while treating. A bit over interact range, allies shuffle around.
    [DataField]
    public float HealRange = 2f;

    // Bleeding below this doesn't make someone a patient (still treated while channelling).
    [DataField]
    public float MinBleed = 1f;

    // Skip the last patient for this long after a channel ends, unless they're crit.
    [DataField]
    public float RetryDelay = 8f;

    [ViewVariables]
    public EntityUid? LastPatient;

    [ViewVariables]
    public TimeSpan LastPatientUntil;

    // Clamped to at least MinTickInterval.
    [DataField]
    public float TickInterval = 0.8f;

    // Give up on one patient after this.
    [DataField]
    public float MaxChannelTime = 20f;

    [DataField]
    public float BleedReductionPerTick = 3f;

    // Blood put back per tick while the patient is below MinBloodLevel.
    [DataField]
    public float BloodRestorePerTick = 6f;

    // Blood fill fraction below this needs treatment.
    [DataField]
    public float MinBloodLevel = 0.9f;

    [DataField]
    public List<string> StatusEffectsToRemove = new() { "Stun", "KnockedDown", "SlowedDown", "Jitter" };

    [DataField]
    public bool Extinguish = true;

    // Stop when the medic got hit since the last tick.
    [DataField]
    public bool InterruptOnDamage = true;

    [ViewVariables]
    public EntityUid? Patient;

    [ViewVariables]
    public float TickAccumulator;

    [ViewVariables]
    public float ChannelTime;

    [ViewVariables]
    public FixedPoint2 LastOwnDamage;
}

// Claim on a patient so two medics don't treat the same one.
[RegisterComponent, Access(typeof(NPCCombatMedicSystem))]
public sealed partial class NPCBeingTreatedComponent : Component
{
    [ViewVariables]
    public EntityUid Medic;
}

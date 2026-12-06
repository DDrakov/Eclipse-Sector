using Content.Server.Atmos.EntitySystems;
using Content.Server.NPC.HTN;
using Content.Shared.ActionBlocker;
using Content.Shared.Atmos.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Silicons.Bots;
using Content.Shared.StatusEffect;
using Robust.Shared.Timing;

namespace Content.Server._Eclipse.NPC.Medic;

public sealed class NPCCombatMedicSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private MedibotSystem _medibot = default!;
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private NPCDebugSystem _debug = default!;

    private EntityQuery<DamageableComponent> _damageQuery;
    private EntityQuery<BloodstreamComponent> _bloodQuery;
    private EntityQuery<FlammableComponent> _fireQuery;
    private EntityQuery<NPCBeingTreatedComponent> _claimQuery;
    private EntityQuery<NpcFactionMemberComponent> _factionQuery;

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    public override void Initialize()
    {
        base.Initialize();
        _damageQuery = GetEntityQuery<DamageableComponent>();
        _bloodQuery = GetEntityQuery<BloodstreamComponent>();
        _fireQuery = GetEntityQuery<FlammableComponent>();
        _claimQuery = GetEntityQuery<NPCBeingTreatedComponent>();
        _factionQuery = GetEntityQuery<NpcFactionMemberComponent>();

        SubscribeLocalEvent<NPCCombatMedicComponent, ComponentShutdown>(OnMedicShutdown);
    }

    private void OnMedicShutdown(Entity<NPCCombatMedicComponent> ent, ref ComponentShutdown args)
    {
        StopTreatment(ent);
    }

    // Patients in range, best first.
    public void GetPatients(EntityUid medic, NPCCombatMedicComponent comp, List<(EntityUid Patient, float Score)> patients)
    {
        patients.Clear();

        if (_timing.CurTime < comp.NextSearch || !_factionQuery.TryComp(medic, out var medicFaction))
            return;

        var curTime = _timing.CurTime;
        var medicPos = _transform.GetMapCoordinates(medic);
        _mobs.Clear();
        _lookup.GetEntitiesInRange(medicPos, comp.SearchRange, _mobs);

        foreach (var mob in _mobs)
        {
            var uid = mob.Owner;
            if (uid == medic ||
                _mobState.IsDead(uid, mob.Comp) ||
                _claimQuery.TryComp(uid, out var claim) && claim.Medic != medic ||
                !_factionQuery.TryComp(uid, out var faction) ||
                !_faction.IsEntityFriendly((medic, medicFaction), (uid, faction)))
            {
                continue;
            }

            // Just treated (or gave up on): fight for a bit unless they're dying.
            var crit = _mobState.IsCritical(uid, mob.Comp);
            if (uid == comp.LastPatient && curTime < comp.LastPatientUntil && !crit)
                continue;

            if (!NeedsTreatment(medic, uid, comp, true, comp.MinBleed))
                continue;

            var distance = (_transform.GetMapCoordinates(uid).Position - medicPos.Position).Length();
            patients.Add((uid, Score(uid, mob.Comp, distance)));
        }

        // Nobody to treat: skip the lookup on the next few replans.
        if (patients.Count == 0)
            comp.NextSearch = _timing.CurTime + TimeSpan.FromSeconds(comp.SearchInterval);

        patients.Sort((a, b) => b.Score.CompareTo(a.Score));
    }

    // All candidates were unreachable.
    public void DelaySearch(NPCCombatMedicComponent comp)
    {
        comp.NextSearch = _timing.CurTime + TimeSpan.FromSeconds(comp.SearchInterval);
    }

    // Crit first, then most damage, then bleeding, then closest.
    private float Score(EntityUid patient, MobStateComponent mobState, float distance)
    {
        var score = _mobState.IsCritical(patient, mobState) ? 1000f : 0f;

        if (_damageQuery.TryComp(patient, out var damage))
            score += damage.TotalDamage.Float();

        if (_bloodQuery.TryComp(patient, out var blood))
            score += blood.BleedAmount * 10f;

        return score - distance * 5f;
    }

    // Chems count only when the medibot part could inject right now.
    public bool NeedsTreatment(EntityUid medic, EntityUid patient, NPCCombatMedicComponent comp, bool includeChems, float minBleed = 0f)
    {
        if (NeedsDirectTreatment(patient, comp, minBleed))
            return true;

        return includeChems &&
               TryComp<MedibotComponent>(medic, out var bot) &&
               _medibot.CheckInjectable((medic, bot), patient);
    }

    // Bleeding, low on blood, a listed debuff, or on fire.
    public bool NeedsDirectTreatment(EntityUid patient, NPCCombatMedicComponent comp, float minBleed = 0f)
    {
        if (_bloodQuery.TryComp(patient, out var blood) &&
            (blood.BleedAmount > MathF.Max(minBleed, 0f) || LowOnBlood((patient, blood), comp)))
        {
            return true;
        }

        if (comp.Extinguish && _fireQuery.TryComp(patient, out var fire) && fire.OnFire)
            return true;

        foreach (var key in comp.StatusEffectsToRemove)
        {
            if (_status.HasStatusEffect(patient, key))
                return true;
        }

        return false;
    }

    public void StartTreatment(Entity<NPCCombatMedicComponent> medic, EntityUid patient)
    {
        StopTreatment(medic);

        medic.Comp.Patient = patient;
        medic.Comp.TickAccumulator = 0f;
        medic.Comp.ChannelTime = 0f;
        medic.Comp.LastOwnDamage = OwnDamage(medic);
        EnsureComp<NPCBeingTreatedComponent>(patient).Medic = medic;
        if (_debug.Enabled)
            _debug.Report(medic, $"treating {Name(patient)} ({(_mobState.IsCritical(patient) ? "crit" : "alive")})");

        TryInject(medic, patient);
    }

    // Per frame: only adds time. Real work at most once per TickInterval.
    public HTNOperatorStatus UpdateTreatment(Entity<NPCCombatMedicComponent> medic, float frameTime)
    {
        var comp = medic.Comp;
        if (comp.Patient is not { } patient)
            return HTNOperatorStatus.Failed;

        comp.TickAccumulator += frameTime;
        comp.ChannelTime += frameTime;

        if (comp.TickAccumulator < MathF.Max(comp.TickInterval, NPCCombatMedicComponent.MinTickInterval))
            return HTNOperatorStatus.Continuing;

        comp.TickAccumulator = 0f;

        if (!ChecksPass(medic, patient))
            return HTNOperatorStatus.Failed;

        // Nothing left to do, e.g. only damage and the chems are already in.
        if (!NeedsTreatment(medic, patient, comp, true))
            return HTNOperatorStatus.Finished;

        Tick(medic, patient);

        return NeedsDirectTreatment(patient, comp) && comp.ChannelTime < comp.MaxChannelTime
            ? HTNOperatorStatus.Continuing
            : HTNOperatorStatus.Finished;
    }

    public void StopTreatment(Entity<NPCCombatMedicComponent> medic)
    {
        if (medic.Comp.Patient is { } patient &&
            _claimQuery.TryComp(patient, out var claim) &&
            claim.Medic == medic.Owner)
        {
            RemComp<NPCBeingTreatedComponent>(patient);
        }

        if (medic.Comp.Patient is { } last)
        {
            if (_debug.Enabled)
                _debug.Report(medic, $"stopped treating {Name(last)}");

            medic.Comp.LastPatient = last;
            medic.Comp.LastPatientUntil = _timing.CurTime + TimeSpan.FromSeconds(medic.Comp.RetryDelay);
        }

        medic.Comp.Patient = null;
    }

    // Cheapest first; any failure ends the channel.
    private bool ChecksPass(Entity<NPCCombatMedicComponent> medic, EntityUid patient)
    {
        if (TerminatingOrDeleted(patient) ||
            !_actionBlocker.CanInteract(medic, patient) ||
            _mobState.IsIncapacitated(medic) ||
            _mobState.IsDead(patient) ||
            !_faction.IsEntityFriendly(medic.Owner, patient) ||
            !_interaction.InRangeUnobstructed(medic.Owner, patient, medic.Comp.HealRange))
        {
            return false;
        }

        var damage = OwnDamage(medic);
        if (medic.Comp.InterruptOnDamage && damage > medic.Comp.LastOwnDamage)
            return false;

        medic.Comp.LastOwnDamage = damage;
        return true;
    }

    private void Tick(Entity<NPCCombatMedicComponent> medic, EntityUid patient)
    {
        var comp = medic.Comp;

        if (_bloodQuery.TryComp(patient, out var blood))
        {
            if (blood.BleedAmount > 0f)
                _bloodstream.TryModifyBleedAmount((patient, blood), -comp.BleedReductionPerTick);

            if (LowOnBlood((patient, blood), comp))
                _bloodstream.TryModifyBloodLevel((patient, blood), comp.BloodRestorePerTick);
        }

        foreach (var key in comp.StatusEffectsToRemove)
        {
            _status.TryRemoveStatusEffect(patient, key);
        }

        if (comp.Extinguish && _fireQuery.TryComp(patient, out var fire) && fire.OnFire)
            _flammable.Extinguish(patient, fire);

        // Re-injects once the medibot's per-patient cooldown is over.
        TryInject(medic, patient);
    }

    private bool LowOnBlood(Entity<BloodstreamComponent> patient, NPCCombatMedicComponent comp)
    {
        return comp.BloodRestorePerTick > 0f &&
               _bloodstream.GetBloodLevelPercentage((patient, patient.Comp)) < comp.MinBloodLevel;
    }

    private void TryInject(EntityUid medic, EntityUid patient)
    {
        if (TryComp<MedibotComponent>(medic, out var bot) && _medibot.CheckInjectable((medic, bot), patient))
            _medibot.TryInject((medic, bot), patient);
    }

    private FixedPoint2 OwnDamage(EntityUid uid)
    {
        return _damageQuery.TryComp(uid, out var damage) ? damage.TotalDamage : FixedPoint2.Zero;
    }
}

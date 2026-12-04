using Content.Shared.NPC.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Projectiles;
using Robust.Shared.Physics.Events;

namespace Content.Shared._Eclipse.NPC;

/// <summary>
/// Lets shots from a <see cref="FactionIFFComponent"/> shooter pass through the shooter's faction friends.
/// </summary>
/// <remarks>
/// <see cref="SharedProjectileSystem"/> already owns the projectile side of <see cref="PreventCollideEvent"/>,
/// and the event bus allows one handler per component and event. The engine raises the event on both
/// bodies, so this system listens on the struck entity's <see cref="NpcFactionMemberComponent"/> instead.
/// That also covers Mono's fast-projectile raycast path, which raises the event on the hit entity.
/// Hitscan and NPC fire checks call <see cref="ShouldPassThrough"/> directly.
/// </remarks>
public sealed class FactionIFFSystem : EntitySystem
{
    [Dependency] private NpcFactionSystem _faction = default!;

    private EntityQuery<FactionIFFComponent> _iffQuery;
    private EntityQuery<NpcFactionMemberComponent> _factionQuery;
    private EntityQuery<ProjectileComponent> _projectileQuery;

    public override void Initialize()
    {
        base.Initialize();

        _iffQuery = GetEntityQuery<FactionIFFComponent>();
        _factionQuery = GetEntityQuery<NpcFactionMemberComponent>();
        _projectileQuery = GetEntityQuery<ProjectileComponent>();

        SubscribeLocalEvent<NpcFactionMemberComponent, PreventCollideEvent>(OnFactionMemberPreventCollide);
    }

    private void OnFactionMemberPreventCollide(Entity<NpcFactionMemberComponent> ent, ref PreventCollideEvent args)
    {
        if (args.Cancelled || !_projectileQuery.TryComp(args.OtherEntity, out var projectile))
            return;

        if (ShouldPassThrough(projectile.Shooter, ent.Owner))
            args.Cancelled = true;
    }

    /// <summary>
    /// True when <paramref name="shooter"/> has IFF enabled and <paramref name="other"/> is friendly to it,
    /// so a shot from the shooter should not hit <paramref name="other"/>.
    /// </summary>
    public bool ShouldPassThrough(EntityUid? shooter, EntityUid other)
    {
        if (shooter is not { } shooterUid || shooterUid == other)
            return false;

        if (!_iffQuery.TryComp(shooterUid, out var iff) || !iff.Enabled)
            return false;

        if (!_factionQuery.TryComp(shooterUid, out var shooterFaction) ||
            !_factionQuery.TryComp(other, out var otherFaction))
        {
            return false;
        }

        return _faction.IsEntityFriendly((shooterUid, shooterFaction), (other, otherFaction));
    }
}

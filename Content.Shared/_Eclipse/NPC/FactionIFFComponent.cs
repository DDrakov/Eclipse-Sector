namespace Content.Shared._Eclipse.NPC;

/// <summary>
/// Faction projectile IFF. Projectiles and hitscan shots fired by an entity with this component pass
/// through entities that are friendly to the shooter's NPC factions, and NPC fire checks no longer treat
/// those friendlies as blocking line of fire.
/// </summary>
/// <remarks>
/// Only area effects are left out: explosions, smoke and flashes still hurt allies.
/// Friendliness is read from the shooter at the moment of impact, so a projectile whose shooter has
/// already been deleted no longer gets IFF.
/// </remarks>
[RegisterComponent, Access(typeof(FactionIFFSystem))]
public sealed partial class FactionIFFComponent : Component
{
    /// <summary>
    /// Turns IFF off without removing the component, e.g. from VV.
    /// </summary>
    [DataField]
    public bool Enabled = true;
}

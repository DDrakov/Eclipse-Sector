using System.Linq;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Clothing;
using Content.Shared.PDA;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Preferences.Loadouts.Effects;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Eclipse.Roles;

/// <summary>
/// Finds setup mistakes in a role that the game only shows later, as a crash or as something missing.
/// </summary>
/// <remarks>
/// Prototype lookups are cached on creation, so make a new one after prototypes are reloaded.
/// </remarks>
public sealed class RoleAudit
{
    /// <summary>
    /// The inventory slot that holds the PDA or ID card.
    /// </summary>
    private const string IdSlot = "id";

    /// <summary>
    /// What <see cref="JobPrototype.Supervisors"/> says when a job doesn't set it.
    /// </summary>
    private const string NoSupervisors = "nobody";

    private readonly IPrototypeManager _prototypes;
    private readonly SharedRoleSystem _roles;
    private readonly ILocalizationManager _localization;
    private readonly IComponentFactory _factory;

    private readonly Dictionary<string, List<string>> _trackerJobs = new();
    private readonly HashSet<ProtoId<AccessLevelPrototype>> _consoleAccess = new();

    public RoleAudit(
        IPrototypeManager prototypes,
        SharedRoleSystem roles,
        ILocalizationManager localization,
        IComponentFactory factory)
    {
        _prototypes = prototypes;
        _roles = roles;
        _localization = localization;
        _factory = factory;

        foreach (var job in _prototypes.EnumeratePrototypes<JobPrototype>())
        {
            _trackerJobs.GetOrNew(job.PlayTimeTracker.Id).Add(job.ID);
        }

        foreach (var entity in _prototypes.EnumeratePrototypes<EntityPrototype>())
        {
            if (entity.TryComp<IdCardConsoleComponent>(out var console, _factory))
                _consoleAccess.UnionWith(console.AccessLevels);
        }
    }

    /// <summary>
    /// Whether an ID card console can write this level. Editing a card strips every level it can't.
    /// </summary>
    public bool IsOnIdConsole(string level)
    {
        return _consoleAccess.Contains(level);
    }

    /// <summary>
    /// Runs every check on one role.
    /// </summary>
    /// <param name="job">The role to check.</param>
    /// <param name="maps">Map slots and spawn markers, or null to skip those checks.</param>
    public List<RoleAuditIssue> Check(JobPrototype job, RoleMapData? maps = null)
    {
        var issues = new List<RoleAuditIssue>();

        CheckPlaytime(job, issues);
        CheckDepartments(job, issues);
        CheckText(job, issues);
        CheckAccess(job, issues);
        CheckGear(job, issues);

        if (maps != null && job.SetPreference)
            CheckMaps(job, maps, issues);

        // Shared loadout groups can report the same problem more than once.
        return issues.Distinct().OrderBy(i => i.Severity).ToList();
    }

    /// <summary>
    /// Checks that a requirement can be shown and can be met.
    /// </summary>
    /// <param name="requirement">The requirement to check.</param>
    /// <param name="source">Id of the prototype that has it, for the message.</param>
    /// <param name="issues">Gets any problem found.</param>
    public void CheckRequirement(JobRequirement requirement, string source, List<RoleAuditIssue> issues)
    {
        switch (requirement)
        {
            case RoleTimeRequirement role when !_trackerJobs.ContainsKey(role.Role.Id):
                AddError(issues, "role-audit-tracker-no-job", ("source", source), ("tracker", role.Role.Id));
                break;

            case DepartmentTimeRequirement department when !_prototypes.HasIndex(department.Department):
                AddError(issues,
                    "role-audit-department-missing",
                    ("source", source),
                    ("department", department.Department.Id));
                break;

            case DepartmentTimeRequirement { Inverted: false } department
                when !_prototypes.Index(department.Department).Roles.Any(r => _prototypes.HasIndex(r)):
                AddError(issues,
                    "role-audit-department-empty",
                    ("source", source),
                    ("department", department.Department.Id));
                break;
        }
    }

    /// <summary>
    /// Every requirement a loadout has, including the ones in shared effect groups.
    /// </summary>
    public IEnumerable<JobRequirement> GetRequirements(LoadoutPrototype loadout)
    {
        return GetRequirements(loadout.Effects.Concat(loadout.HideEffects), new HashSet<string>());
    }

    private IEnumerable<JobRequirement> GetRequirements(IEnumerable<LoadoutEffect> effects, HashSet<string> visited)
    {
        foreach (var effect in effects)
        {
            switch (effect)
            {
                case JobRequirementLoadoutEffect requirement:
                    yield return requirement.Requirement;
                    break;

                // The visited check stops effect groups that contain each other from looping forever.
                case GroupLoadoutEffect group
                    when visited.Add(group.Proto.Id) && _prototypes.TryIndex(group.Proto, out var proto):
                    foreach (var nested in GetRequirements(proto.Effects, visited))
                    {
                        yield return nested;
                    }

                    break;
            }
        }
    }

    private void CheckPlaytime(JobPrototype job, List<RoleAuditIssue> issues)
    {
        if (!_prototypes.HasIndex(job.PlayTimeTracker))
            AddError(issues, "role-audit-tracker-missing", ("tracker", job.PlayTimeTracker.Id));

        var sharing = _trackerJobs[job.PlayTimeTracker.Id].Where(id => id != job.ID).ToList();
        if (sharing.Count > 0)
        {
            AddError(issues,
                "role-audit-tracker-shared",
                ("tracker", job.PlayTimeTracker.Id),
                ("jobs", string.Join(", ", sharing)));
        }

        CheckRequirements(_roles.GetJobRequirement(job), job.ID, issues);

        foreach (var set in _roles.GetAlternateJobRequirements(job)?.Values ?? Enumerable.Empty<HashSet<JobRequirement>>())
        {
            CheckRequirements(set, job.ID, issues);
        }

        foreach (var title in job.AlternateTitles)
        {
            if (_prototypes.TryIndex(title, out var proto))
                CheckRequirements(proto.Requirements, title.Id, issues);
            else
                AddMissing(issues, job.ID, title.Id);
        }

        if (job.Ranks == null)
            return;

        foreach (var (rank, requirements) in job.Ranks)
        {
            CheckRequirements(requirements, rank.Id, issues);
        }
    }

    private void CheckRequirements(
        IEnumerable<JobRequirement>? requirements,
        string source,
        List<RoleAuditIssue> issues)
    {
        foreach (var requirement in requirements ?? Enumerable.Empty<JobRequirement>())
        {
            CheckRequirement(requirement, source, issues);
        }
    }

    private void CheckDepartments(JobPrototype job, List<RoleAuditIssue> issues)
    {
        var departments = _prototypes.EnumeratePrototypes<DepartmentPrototype>()
            .Where(d => d.Roles.Contains(job.ID))
            .ToList();

        if (departments.Count == 0 && job.SetPreference)
            AddWarning(issues, "role-audit-no-department");

        var primary = departments.Where(d => d.Primary).Select(d => d.ID).ToList();
        if (primary.Count > 1)
            AddError(issues, "role-audit-primary-departments", ("departments", string.Join(", ", primary)));
    }

    private void CheckText(JobPrototype job, List<RoleAuditIssue> issues)
    {
        CheckTextKey(job.Name, issues);
        CheckTextKey(job.PlayTimeTracker.Id, issues);

        if (job.Description != null)
            CheckTextKey(job.Description, issues);
        else if (job.SetPreference)
            AddWarning(issues, "role-audit-no-description");

        if (job.Supervisors != NoSupervisors)
            CheckTextKey(job.Supervisors, issues);
    }

    private void CheckTextKey(string key, List<RoleAuditIssue> issues)
    {
        if (!_localization.HasString(key))
            AddWarning(issues, "role-audit-no-text", ("key", key));
    }

    private void CheckAccess(JobPrototype job, List<RoleAuditIssue> issues)
    {
        foreach (var group in job.AccessGroups.Concat(job.ExtendedAccessGroups))
        {
            if (!_prototypes.HasIndex(group))
                AddMissing(issues, job.ID, group.Id);
        }

        // Without an ID card there is nothing for a console to edit.
        if (job.JobEntity != null)
            return;

        var stripped = new List<string>();
        foreach (var level in RoleAccessResolver.Resolve(job, _prototypes, _factory).Keys)
        {
            if (!_prototypes.TryIndex<AccessLevelPrototype>(level, out var proto))
                AddMissing(issues, job.ID, level);
            else if (proto.CanAddToIdCard && !IsOnIdConsole(level))
                stripped.Add(level);
        }

        if (stripped.Count > 0)
            AddWarning(issues, "role-audit-not-on-console", ("levels", string.Join(", ", stripped)));
    }

    private void CheckGear(JobPrototype job, List<RoleAuditIssue> issues)
    {
        if (job.JobEntity is { } body)
        {
            if (!_prototypes.HasIndex(body))
                AddMissing(issues, job.ID, body.Id);
            return;
        }

        _prototypes.TryIndex(job.StartingGear, out var gear);
        if (gear != null)
            CheckItems(gear, gear.ID, issues);
        else if (job.StartingGear is { } gearId)
            AddMissing(issues, job.ID, gearId.Id);

        ProtoId<RoleLoadoutPrototype> loadoutId = LoadoutSystem.GetJobPrototype(job.ID);
        if (!_prototypes.TryIndex(loadoutId, out var role))
        {
            if (job.SetPreference)
                AddError(issues, "role-audit-no-loadout", ("id", loadoutId.Id));
            return;
        }

        var hasId = gear != null && GivesId(gear);
        foreach (var groupId in role.Groups)
        {
            if (!_prototypes.TryIndex(groupId, out var group))
            {
                AddMissing(issues, role.ID, groupId.Id);
                continue;
            }

            hasId |= CheckGroup(group, gear, issues);
        }

        if (!hasId && job.SetPreference)
            AddWarning(issues, "role-audit-no-id");
    }

    /// <summary>
    /// Checks one loadout group and returns whether it always gives an ID card.
    /// </summary>
    private bool CheckGroup(LoadoutGroupPrototype group, StartingGearPrototype? gear, List<RoleAuditIssue> issues)
    {
        CheckTextKey(group.Name, issues);

        var loadouts = new List<LoadoutPrototype>();
        foreach (var id in GetLoadouts(group))
        {
            if (_prototypes.TryIndex(id, out var loadout))
                loadouts.Add(loadout);
            else
                AddMissing(issues, group.ID, id.Id);
        }

        foreach (var loadout in loadouts)
        {
            CheckRequirements(GetRequirements(loadout), loadout.ID, issues);
            CheckItems(loadout, loadout.ID, issues);

            foreach (var slot in GetGear(loadout).SelectMany(g => g.Equipment.Keys))
            {
                if (gear != null && gear.Equipment.TryGetValue(slot, out var item) && !string.IsNullOrEmpty(item.Id))
                {
                    AddWarning(issues,
                        "role-audit-slot-conflict",
                        ("slot", slot),
                        ("item", item.Id),
                        ("group", group.ID));
                }
            }
        }

        if (group.MinLimit <= 0)
            return false;

        if (!loadouts.Any(l => !GetRequirements(l).Any(NeedsPlaytime)))
            AddWarning(issues, "role-audit-group-locked", ("group", group.ID));

        return loadouts.Any(l => GetGear(l).Any(GivesId));
    }

    /// <summary>
    /// Every loadout a group offers, including the ones from its subgroups.
    /// </summary>
    public IEnumerable<ProtoId<LoadoutPrototype>> GetLoadouts(LoadoutGroupPrototype group)
    {
        foreach (var loadout in group.Loadouts)
        {
            yield return loadout;
        }

        // The game only looks one level deep as well.
        foreach (var subgroup in group.Subgroups)
        {
            if (!_prototypes.TryIndex(subgroup, out var proto))
                continue;

            foreach (var loadout in proto.Loadouts)
            {
                yield return loadout;
            }
        }
    }

    /// <summary>
    /// The loadout's own items and those of the starting gear it points at.
    /// </summary>
    public IEnumerable<IEquipmentLoadout> GetGear(LoadoutPrototype loadout)
    {
        yield return loadout;

        if (_prototypes.TryIndex(loadout.StartingGear, out var gear))
            yield return gear;
    }

    private void CheckItems(IEquipmentLoadout gear, string source, List<RoleAuditIssue> issues)
    {
        var items = gear.Equipment.Values
            .Concat(gear.Inhand)
            .Concat(gear.Storage.Values.SelectMany(i => i));

        foreach (var item in items)
        {
            // An empty id is a valid way to clear a slot that a parent fills.
            if (!string.IsNullOrEmpty(item.Id) && !_prototypes.HasIndex(item))
                AddMissing(issues, source, item.Id);
        }

        if (gear is LoadoutPrototype { StartingGear: { } nested })
        {
            if (_prototypes.TryIndex(nested, out var nestedGear))
                CheckItems(nestedGear, nested.Id, issues);
            else
                AddMissing(issues, source, nested.Id);
        }
    }

    private bool GivesId(IEquipmentLoadout gear)
    {
        if (!gear.Equipment.TryGetValue(IdSlot, out var item) || !_prototypes.TryIndex(item, out var proto))
            return false;

        return proto.TryComp<IdCardComponent>(out _, _factory)
               || proto.TryComp<PdaComponent>(out var pda, _factory)
               && (pda.IdCard != null || pda.IdSlot.StartingItem != null);
    }

    private static bool NeedsPlaytime(JobRequirement requirement)
    {
        return !requirement.Inverted && requirement switch
        {
            RoleTimeRequirement role => role.Time > TimeSpan.Zero,
            DepartmentTimeRequirement department => department.Time > TimeSpan.Zero,
            OverallPlaytimeRequirement overall => overall.Time > TimeSpan.Zero,
            _ => false,
        };
    }

    private void CheckMaps(JobPrototype job, RoleMapData maps, List<RoleAuditIssue> issues)
    {
        if (!maps.RotationSlots.Contains(job.ID))
            AddWarning(issues, "role-audit-no-slots");

        if (!maps.SpawnMarkers.Contains(job.ID))
            AddWarning(issues, "role-audit-no-spawn-marker");
    }

    private void AddMissing(List<RoleAuditIssue> issues, string source, string id)
    {
        AddError(issues, "role-audit-missing", ("source", source), ("id", id));
    }

    private void AddError(List<RoleAuditIssue> issues, string key, params (string, object)[] args)
    {
        issues.Add(new RoleAuditIssue(RoleAuditSeverity.Error, _localization.GetString(key, args)));
    }

    private void AddWarning(List<RoleAuditIssue> issues, string key, params (string, object)[] args)
    {
        issues.Add(new RoleAuditIssue(RoleAuditSeverity.Warning, _localization.GetString(key, args)));
    }
}

/// <summary>
/// One problem found in a role's setup.
/// </summary>
/// <param name="Severity">How bad it is.</param>
/// <param name="Message">What is wrong and what it causes, ready to show.</param>
public readonly record struct RoleAuditIssue(RoleAuditSeverity Severity, string Message);

/// <summary>
/// Map data for <see cref="RoleAudit"/>, passed in because the client doesn't load map prototypes.
/// </summary>
/// <param name="RotationSlots">Ids of jobs with a slot on a map in the rotation.</param>
/// <param name="SpawnMarkers">Ids of jobs that have a spawn marker.</param>
public sealed record RoleMapData(IReadOnlySet<string> RotationSlots, IReadOnlySet<string> SpawnMarkers);

/// <summary>
/// How bad a <see cref="RoleAuditIssue"/> is, worst first.
/// </summary>
public enum RoleAuditSeverity : byte
{
    /// <summary>
    /// Crashes, or part of the role can't work.
    /// </summary>
    Error,

    /// <summary>
    /// Works, but probably not as intended.
    /// </summary>
    Warning,
}

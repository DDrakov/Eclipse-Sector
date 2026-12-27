using System.Linq;
using Content.Shared.Localizations;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.RoleEditor.UI;

/// <summary>
/// Turns job requirements into plain sentences that don't depend on the player's current playtime.
/// </summary>
public static class RequirementDescriber
{
    /// <summary>
    /// Describes a requirement, such as "At least 10h in Medical".
    /// </summary>
    public static string Describe(JobRequirement requirement, IPrototypeManager prototypes)
    {
        switch (requirement)
        {
            case RoleTimeRequirement role:
                return DescribeTime(role.Time,
                    role.Inverted,
                    Loc.GetString("role-editor-where-role", ("name", GetTrackerName(role.Role.Id, prototypes))));

            case DepartmentTimeRequirement department:
                var name = prototypes.TryIndex(department.Department, out var proto)
                    ? Loc.GetString(proto.Name)
                    : department.Department.Id;
                return DescribeTime(department.Time,
                    department.Inverted,
                    Loc.GetString("role-editor-where-department", ("name", name)));

            case OverallPlaytimeRequirement overall:
                return DescribeTime(overall.Time, overall.Inverted, Loc.GetString("role-editor-where-overall"));

            case AgeRequirement age:
                return Loc.GetString(age.Inverted ? "role-editor-requirement-age-max" : "role-editor-requirement-age-min",
                    ("age", age.RequiredAge));

            case SpeciesRequirement species:
                return DescribeList("species", species.Inverted, species.Species.Select(s => s.Id));

            case TraitsRequirement traits:
                return DescribeList("traits", traits.Inverted, traits.Traits.Select(t => t.Id));

            default:
                return requirement.GetType().Name;
        }
    }

    /// <summary>
    /// The name of the role that uses a playtime tracker, or the tracker's id when none does.
    /// </summary>
    public static string GetTrackerName(string tracker, IPrototypeManager prototypes)
    {
        return prototypes.EnumeratePrototypes<JobPrototype>()
            .FirstOrDefault(j => j.PlayTimeTracker.Id == tracker)?.LocalizedName ?? tracker;
    }

    private static string DescribeTime(TimeSpan time, bool inverted, string where)
    {
        return Loc.GetString(inverted ? "role-editor-requirement-time-max" : "role-editor-requirement-time-min",
            ("time", ContentLocalizationManager.FormatPlaytime(time)),
            ("where", where));
    }

    private static string DescribeList(string kind, bool inverted, IEnumerable<string> ids)
    {
        return Loc.GetString(inverted ? $"role-editor-requirement-{kind}-not" : $"role-editor-requirement-{kind}",
            ("list", string.Join(", ", ids)));
    }
}

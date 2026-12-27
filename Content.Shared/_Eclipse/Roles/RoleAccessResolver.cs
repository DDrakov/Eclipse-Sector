using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Eclipse.Roles;

/// <summary>
/// Works out which access levels a role ends up with and what grants each one.
/// </summary>
public static class RoleAccessResolver
{
    /// <summary>
    /// Lists the role's access levels with the ids of the access groups that grant them.
    /// </summary>
    /// <remarks>
    /// An empty id in the list means the level is granted directly instead of through a group.
    /// </remarks>
    /// <param name="job">The role to resolve.</param>
    /// <param name="prototypes">Used to look up access groups and the role's own body.</param>
    /// <param name="factory">Used to read the access component of the role's own body.</param>
    public static SortedDictionary<string, List<string>> Resolve(
        JobPrototype job,
        IPrototypeManager prototypes,
        IComponentFactory factory)
    {
        if (job.JobEntity is not { } body)
            return Collect(job.Access, job.AccessGroups, prototypes);

        // Roles with their own body never get an ID card, so the job's access is ignored.
        return prototypes.TryIndex(body, out var proto) && proto.TryComp<AccessComponent>(out var access, factory)
            ? Collect(access.Tags, access.Groups, prototypes)
            : new SortedDictionary<string, List<string>>();
    }

    /// <summary>
    /// Lists the levels the role gets on top when the station turns on extended access.
    /// </summary>
    public static SortedDictionary<string, List<string>> ResolveExtended(JobPrototype job, IPrototypeManager prototypes)
    {
        return job.JobEntity != null
            ? new SortedDictionary<string, List<string>>()
            : Collect(job.ExtendedAccess, job.ExtendedAccessGroups, prototypes);
    }

    private static SortedDictionary<string, List<string>> Collect(
        IEnumerable<ProtoId<AccessLevelPrototype>> levels,
        IEnumerable<ProtoId<AccessGroupPrototype>> groups,
        IPrototypeManager prototypes)
    {
        var result = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var level in levels)
        {
            result.GetOrNew(level.Id).Add(string.Empty);
        }

        foreach (var group in groups)
        {
            if (!prototypes.TryIndex(group, out var proto))
                continue;

            foreach (var level in proto.Tags)
            {
                result.GetOrNew(level.Id).Add(group.Id);
            }
        }

        return result;
    }
}

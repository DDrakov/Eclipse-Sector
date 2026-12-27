using System.Collections.Generic;
using System.Linq;
using Content.Shared._Eclipse.Roles;
using Content.Shared.Players.PlayTimeTracking;
using Content.Shared.Roles;
using Robust.Shared.Localization;
using Robust.UnitTesting;

namespace Content.IntegrationTests.Tests._Eclipse.Roles;

/// <summary>
/// Runs the role editor's checks on every role players can pick.
/// </summary>
[TestFixture]
[TestOf(typeof(RoleAudit))]
public sealed class RoleAuditTest
{
    [Test]
    public async Task SelectableRolesHaveNoErrors()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;

        await server.WaitAssertion(() =>
        {
            var audit = CreateAudit(server);
            var jobs = server.ProtoMan.EnumeratePrototypes<DepartmentPrototype>()
                .Where(d => !d.EditorHidden)
                .SelectMany(d => d.Roles)
                .Distinct()
                .Select(id => server.ProtoMan.Index(id))
                .Where(j => j.SetPreference && !j.AdminWhitelist)
                .ToList();

            Assert.That(jobs, Is.Not.Empty, "No role was checked, so the test checked nothing");

            Assert.Multiple(() =>
            {
                foreach (var job in jobs)
                {
                    var errors = audit.Check(job)
                        .Where(i => i.Severity == RoleAuditSeverity.Error)
                        .Select(i => i.Message)
                        .ToList();

                    Assert.That(errors, Is.Empty, $"{job.ID}: {string.Join("; ", errors)}");
                }
            });
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// A requirement on a tracker without a job crashes the loadout window, so the checks must catch it.
    /// </summary>
    [Test]
    public async Task TrackerWithoutJobIsAnError()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;

        await server.WaitAssertion(() =>
        {
            var issues = new List<RoleAuditIssue>();
            var requirement = new RoleTimeRequirement
            {
                Role = PlayTimeTrackingShared.TrackerAdmin,
                Time = TimeSpan.FromHours(1),
            };

            CreateAudit(server).CheckRequirement(requirement, "Test", issues);

            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].Severity, Is.EqualTo(RoleAuditSeverity.Error));
        });

        await pair.CleanReturnAsync();
    }

    private static RoleAudit CreateAudit(RobustIntegrationTest.ServerIntegrationInstance server)
    {
        return new RoleAudit(
            server.ProtoMan,
            server.System<SharedRoleSystem>(),
            server.ResolveDependency<ILocalizationManager>(),
            server.EntMan.ComponentFactory);
    }
}

using System.Collections.Generic;
using System.Linq;
using Content.Server.Station.Systems;
using Content.Shared._Eclipse.Roles;
using Content.Shared.Clothing;
using Content.Shared.Inventory;
using Content.Shared.Preferences;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Eclipse.Roles;

/// <summary>
/// Keeps the role editor's preview honest: what <see cref="RoleGearResolver"/> says is worn must match a real spawn.
/// </summary>
[TestFixture]
[TestOf(typeof(RoleGearResolver))]
public sealed class RoleGearResolverTest
{
    [Test]
    public async Task ResolverMatchesServerSpawn()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var prototypes = server.ProtoMan;
        var spawning = server.System<StationSpawningSystem>();
        var inventory = server.System<InventorySystem>();
        var testMap = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var dependencies = IoCManager.Instance;
            var compared = 0;

            foreach (var job in prototypes.EnumeratePrototypes<JobPrototype>().OrderBy(j => j.ID))
            {
                ProtoId<RoleLoadoutPrototype> loadoutId = LoadoutSystem.GetJobPrototype(job.ID);
                if (!job.SetPreference || job.JobEntity != null || !prototypes.HasIndex(loadoutId))
                    continue;

                var profile = new HumanoidCharacterProfile();
                var loadout = new RoleLoadout(loadoutId);
                loadout.SetDefault(profile, null, prototypes);
                loadout.EnsureValid(profile, null, dependencies);

                // Without a session the server refuses priced items, which the resolver assumes are affordable.
                if (loadout.SelectedLoadouts.Values.SelectMany(x => x).Any(x => prototypes.Index(x.Prototype).Price > 0))
                    continue;

                profile.SetLoadout(loadout);
                var mob = spawning.SpawnPlayerMob(testMap.GridCoords, job.ID, profile, station: null);

                Assert.That(inventory.TryGetSlots(mob, out var slots));
                var expected = RoleGearResolver.Resolve(job, loadout, slots.Select(s => s.Name), prototypes)
                    .Where(x => x.Placement == GearPlacement.Worn)
                    .ToDictionary(x => x.Slot, x => x.Item.Id);

                var actual = new Dictionary<string, string>();
                var worn = inventory.GetSlotEnumerator(mob);
                while (worn.NextItem(out var item, out var slot))
                {
                    actual[slot.Name] = entities.GetComponent<MetaDataComponent>(item).EntityPrototype.ID;
                }

                Assert.That(actual, Is.EquivalentTo(expected), $"Worn gear of {job.ID} differs from the resolver");

                entities.DeleteEntity(mob);
                compared++;
            }

            Assert.That(compared, Is.GreaterThan(0), "No role was compared, so the test checked nothing");
        });

        await pair.CleanReturnAsync();
    }
}

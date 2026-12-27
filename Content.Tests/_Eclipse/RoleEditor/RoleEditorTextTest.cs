using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Content.RoleEditor.Editing;
using NUnit.Framework;

namespace Content.Tests._Eclipse.RoleEditor;

/// <summary>
/// The role editor writes to the repo, so its edits must never touch a line they weren't meant for.
/// </summary>
[TestFixture]
[TestOf(typeof(YamlPrototypeText))]
public sealed class RoleEditorTextTest
{
    private const string Marker = "# Eclipse: test";

    private const string Job = """
        # A comment above.
        - type: job
          id: Tester
          setPreference: false # Frontier
          requirements:
            - !type:OverallPlaytimeRequirement
              time: 144000 #40 hrs
            # Kept comment.
            - !type:DepartmentTimeRequirement
              department: Medical
              time: 36000 # 10 hrs
          icon: "JobIconTester"
          access:
          - Medical
          - Command # Frontier
          # - Brig

        - type: startingGear
          id: TesterGear
          equipment:
            id: TesterPDA

        """;

    private static readonly string[] Requirements = ["requirements"];
    private static readonly string[] Access = ["access"];

    [Test]
    public void EveryRoleFileSurvivesUnchanged()
    {
        var kinds = new HashSet<string> { "job", "startingGear", "roleLoadout", "loadoutGroup", "department" };
        var count = 0;

        foreach (var path in Directory.EnumerateFiles(FindPrototypes(), "*.yml", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(path);
            foreach (var (kind, id) in YamlPrototypeText.GetPrototypes(text).Where(p => kinds.Contains(p.Kind)))
            {
                count++;
                Assert.That(new YamlPrototypeText(text, kind, id).ToString(), Is.EqualTo(text), $"{path}: {id}");
            }
        }

        Assert.That(count, Is.GreaterThan(100), "Hardly any role was found, so the test checked nothing");
    }

    [Test]
    public void ChangingATimeChangesOneLine()
    {
        var yaml = Edit(y => y.SetItemValue(Requirements, 0, "time", "72000", "20 hrs"));
        AssertChange(yaml, "      time: 144000 #40 hrs", "      time: 72000 # 20 hrs # Eclipse: test");
    }

    [Test]
    public void ValuesKeepQuotesAndForeignComments()
    {
        AssertChange(Edit(y => y.SetValue(["setPreference"], "true")),
            "  setPreference: false # Frontier",
            "  setPreference: true # Frontier # Eclipse: test");
        AssertChange(Edit(y => y.SetValue(["icon"], "JobIconOther")),
            "  icon: \"JobIconTester\"",
            "  icon: \"JobIconOther\" # Eclipse: test");
    }

    [Test]
    public void ListItemsAreAddedAndRemoved()
    {
        AssertChange(Edit(y => y.AddItem(Access, "Chemistry")), null, "  - Chemistry # Eclipse: test");
        AssertChange(Edit(y => y.RemoveItem(Access, "Medical")), "  - Medical", null);

        // The comment between the two items stays.
        var removed = Edit(y => y.RemoveItemAt(Requirements, 0));
        Assert.That(removed, Does.Contain("# Kept comment.").And.Not.Contain("144000"));

        var empty = Edit(y =>
        {
            y.RemoveItem(Access, "Medical");
            y.RemoveItem(Access, "Command");
        });
        Assert.That(empty, Does.Not.Contain("access:"));
    }

    [Test]
    public void MissingFieldsAreAdded()
    {
        var yaml = new YamlPrototypeText(Job, "startingGear", "TesterGear", Marker);
        yaml.AddItem(["storage", "back"], "Flash");
        Assert.That(Normalize(yaml.ToString()),
            Does.EndWith("    id: TesterPDA\n  storage: # Eclipse\n    back: # Eclipse\n    - Flash # Eclipse: test\n"));
    }

    [Test]
    public void OurOwnFilesGetNoMarkers()
    {
        var yaml = new YamlPrototypeText(Job, "job", "Tester");
        yaml.AddItem(Access, "Chemistry");
        Assert.That(yaml.ToString(), Does.Not.Contain("Eclipse"));
    }

    [Test]
    public void UnknownLayoutsAreRefused()
    {
        const string text = "- type: loadoutGroup\n  id: Test\n  loadouts: [ A, B ]\n";
        var yaml = new YamlPrototypeText(text, "loadoutGroup", "Test");

        Assert.Throws<EditException>(() => yaml.AddItem(["loadouts"], "C"));
        Assert.Throws<EditException>(() => yaml.SetValue(["loadouts"], "C"));
        Assert.Throws<EditException>(() => new YamlPrototypeText("a\r\nb\n", "job", "Test"));
        Assert.That(yaml.ToString(), Is.EqualTo(text));
    }

    [Test]
    public void TextIsChangedMovedAndRemoved()
    {
        const string text = "first = One\nsecond = Two\n    more\nthird = Three\n";

        var changed = new FluentText(text);
        changed.Set("second", "New");
        Assert.That(changed.ToString(), Is.EqualTo("first = One\nsecond = New\nthird = Three\n"));

        var removed = new FluentText(text);
        removed.Remove("second");
        Assert.That(removed.ToString(), Is.EqualTo("first = One\nthird = Three\n"));

        Assert.Throws<EditException>(() => removed.Set("first", "{ $bad }"));
    }

    [Test]
    public void NewLoadoutsAreWritten()
    {
        var plain = new NewLoadout("TesterBoots", "ClothingShoesBoots", LoadoutPlace.Worn, "shoes");
        Assert.That(string.Join('\n', NewPrototypeText.Loadout(plain)), Is.EqualTo("""
            - type: loadout
              id: TesterBoots
              equipment:
                shoes: ClothingShoesBoots
            """.ReplaceLineEndings("\n")));

        var locked = new NewLoadout("TesterFlash", "Flash", LoadoutPlace.Stored, "back")
        {
            Price = 50,
            Playtime = new PlaytimeLock("RoleTimeRequirement", "role: JobTester", "36000", "10 hrs"),
            Species = ["Vox"],
            Sex = "Male",
        };
        Assert.That(string.Join('\n', NewPrototypeText.Loadout(locked)), Is.EqualTo("""
            - type: loadout
              id: TesterFlash
              price: 50
              effects:
              - !type:JobRequirementLoadoutEffect
                requirement:
                  !type:RoleTimeRequirement
                  role: JobTester
                  time: 36000 # 10 hrs
              - !type:SpeciesLoadoutEffect
                species:
                - Vox
              - !type:SexLoadoutEffect
                sex:
                - Male
              storage:
                back:
                - Flash
            """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void NewPrototypesCanBeEditedAgain()
    {
        var group = new NewLoadoutGroup("TesterBoots", "loadout-group-tester-boots", "Tester boots", 0, 1);
        var text = string.Join('\n', NewPrototypeText.Group(group, "First")) + "\n";

        var yaml = new YamlPrototypeText(text, "loadoutGroup", "TesterBoots");
        yaml.AddItem(["loadouts"], "Second");
        Assert.That(yaml.ToString(), Is.EqualTo(text + "  - Second\n"));
        Assert.That(text, Does.Contain("minLimit: 0").And.Not.Contain("maxLimit"));
    }

    [Test]
    public void NamesBecomeIds()
    {
        Assert.That(NewPrototypeText.ToId("captain's EVA suit (red)"), Is.EqualTo("CaptainsEVASuitRed"));
        Assert.That(NewPrototypeText.ToLowerWords("Combat Medic", '_'), Is.EqualTo("combat_medic"));
        Assert.That(NewPrototypeText.IsValidId("TesterBoots2"), Is.True);
        Assert.That(NewPrototypeText.IsValidId("Boots: evil"), Is.False);
        Assert.That(NewPrototypeText.TryGetTime("1,5", out var seconds, out var note), Is.True);
        Assert.That((seconds, note), Is.EqualTo(("5400", "1.5 hrs")));
        Assert.That(NewPrototypeText.TryGetTime("-1", out _, out _), Is.False);
    }

    [Test]
    public void DiffShowsOnlyChangedLines()
    {
        var before = string.Join('\n', Enumerable.Range(0, 100));
        var after = before.Replace("\n50\n", "\nnew\n") + "\nlast";

        var changes = LineDiff.Compare(before, after)
            .Where(l => l is { Change: not DiffChange.Same })
            .Select(l => (l.Value.Change, l.Value.Text))
            .ToList();

        Assert.That(changes, Is.EquivalentTo(new[]
        {
            (DiffChange.Removed, "50"),
            (DiffChange.Added, "new"),
            (DiffChange.Added, "last"),
        }));
    }

    private static string Edit(Action<YamlPrototypeText> change)
    {
        var yaml = new YamlPrototypeText(Job, "job", "Tester", Marker);
        change(yaml);
        return yaml.ToString();
    }

    /// <summary>
    /// Checks that an edit replaced one line and left all others alone. Null means the line was only added or removed.
    /// </summary>
    private static void AssertChange(string result, string removed, string added)
    {
        var changes = LineDiff.Compare(Job, result, 0).Where(l => l != null).Select(l => l.Value).ToList();
        var expected = new List<DiffLine>();
        if (removed != null)
            expected.Add(new DiffLine(DiffChange.Removed, removed));
        if (added != null)
            expected.Add(new DiffLine(DiffChange.Added, added));

        Assert.That(changes, Is.EquivalentTo(expected));
    }

    private static string Normalize(string text)
    {
        return text.Replace("\r\n", "\n");
    }

    private static string FindPrototypes()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "Resources", "Prototypes");
            if (Directory.Exists(path))
                return path;
        }

        throw new DirectoryNotFoundException("Resources/Prototypes was not found");
    }
}

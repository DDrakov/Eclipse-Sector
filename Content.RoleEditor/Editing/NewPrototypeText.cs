#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Content.RoleEditor.Editing;

/// <summary>
/// Writes the YAML of new loadouts and the prototypes they need.
/// </summary>
public static class NewPrototypeText
{
    /// <summary>
    /// The lines of a loadout with one item.
    /// </summary>
    public static List<string> Loadout(NewLoadout loadout)
    {
        var lines = new List<string> { "- type: loadout", $"  id: {loadout.Id}" };

        if (loadout.Price > 0)
            lines.Add($"  price: {loadout.Price}");

        AddLocks(loadout, lines);

        switch (loadout.Place)
        {
            case LoadoutPlace.Worn:
                lines.Add("  equipment:");
                lines.Add($"    {loadout.Slot}: {loadout.Item}");
                break;

            case LoadoutPlace.Hand:
                lines.Add("  inhand:");
                lines.Add($"  - {loadout.Item}");
                break;

            case LoadoutPlace.Stored:
                lines.Add("  storage:");
                lines.Add($"    {loadout.Slot}:");
                lines.Add($"    - {loadout.Item}");
                break;
        }

        return lines;
    }

    /// <summary>
    /// The lines of a loadout group with one loadout.
    /// </summary>
    public static List<string> Group(NewLoadoutGroup group, string loadout)
    {
        var lines = new List<string>
        {
            "- type: loadoutGroup",
            $"  id: {group.Id}",
            $"  name: {group.NameKey}",
        };

        // Both are 1 when left out.
        if (group.Min != 1)
            lines.Add($"  minLimit: {group.Min}");
        if (group.Max != 1)
            lines.Add($"  maxLimit: {group.Max}");

        lines.Add("  loadouts:");
        lines.Add($"  - {loadout}");
        return lines;
    }

    /// <summary>
    /// The lines of a role loadout with one group.
    /// </summary>
    public static List<string> RoleLoadout(string id, string group)
    {
        return ["- type: roleLoadout", $"  id: {id}", "  groups:", $"  - {group}"];
    }

    /// <summary>
    /// Turns a name into an id, so "combat medic" becomes "CombatMedic".
    /// </summary>
    public static string ToId(string name)
    {
        return string.Concat(GetWords(name).Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
    }

    /// <summary>
    /// Turns a name into lowercase words with something between them, for file names and text keys.
    /// </summary>
    public static string ToLowerWords(string name, char separator)
    {
        return string.Join(separator, GetWords(name)).ToLowerInvariant();
    }

    /// <summary>
    /// Whether text can be an id without breaking the YAML around it.
    /// </summary>
    public static bool IsValidId(string id)
    {
        return id.Length > 0 && char.IsAsciiLetter(id[0]) && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');
    }

    /// <summary>
    /// Turns typed hours into the seconds used in YAML, plus a comment that keeps them readable.
    /// </summary>
    public static bool TryGetTime(string text, out string seconds, out string note)
    {
        seconds = string.Empty;
        note = string.Empty;

        text = text.Trim().Replace(',', '.');
        if (!double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var hours)
            || hours > 10000)
        {
            return false;
        }

        seconds = Math.Round(hours * 3600).ToString(CultureInfo.InvariantCulture);
        note = $"{hours.ToString("0.##", CultureInfo.InvariantCulture)} hrs";
        return true;
    }

    private static void AddLocks(NewLoadout loadout, List<string> lines)
    {
        if (loadout.Playtime == null && loadout.Species.Count == 0 && loadout.Sex == null)
            return;

        lines.Add("  effects:");

        if (loadout.Playtime is { } playtime)
        {
            lines.Add("  - !type:JobRequirementLoadoutEffect");
            lines.Add("    requirement:");
            lines.Add($"      !type:{playtime.Type}");
            if (playtime.Target != null)
                lines.Add($"      {playtime.Target}");
            lines.Add($"      time: {playtime.Seconds} # {playtime.Note}");
        }

        if (loadout.Species.Count > 0)
        {
            lines.Add("  - !type:SpeciesLoadoutEffect");
            lines.Add("    species:");
            lines.AddRange(loadout.Species.Select(s => $"    - {s}"));
        }

        if (loadout.Sex != null)
        {
            lines.Add("  - !type:SexLoadoutEffect");
            lines.Add("    sex:");
            lines.Add($"    - {loadout.Sex}");
        }
    }

    private static List<string> GetWords(string name)
    {
        var words = new List<string>();
        var word = new StringBuilder();

        foreach (var c in name)
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                word.Append(c);
                continue;
            }

            // An apostrophe is part of the word, "captain's" is one word.
            if (c is '\'' or '\u2019')
                continue;

            Finish();
        }

        Finish();
        return words;

        void Finish()
        {
            if (word.Length > 0)
                words.Add(word.ToString());
            word.Clear();
        }
    }
}

/// <summary>
/// A loadout that doesn't exist yet.
/// </summary>
/// <param name="Id">Its id.</param>
/// <param name="Item">Id of the item it gives.</param>
/// <param name="Place">Where the item goes.</param>
/// <param name="Slot">The slot it is worn in, or the slot of the bag it goes in. Empty for a hand.</param>
public sealed record NewLoadout(string Id, string Item, LoadoutPlace Place, string Slot)
{
    public int Price { get; init; }

    public PlaytimeLock? Playtime { get; init; }

    /// <summary>
    /// The only species that can pick it, or empty for all.
    /// </summary>
    public IReadOnlyList<string> Species { get; init; } = [];

    /// <summary>
    /// The only sex that can pick it, or null for all.
    /// </summary>
    public string? Sex { get; init; }
}

/// <summary>
/// Playtime a new loadout needs.
/// </summary>
/// <param name="Type">Name of the requirement type.</param>
/// <param name="Target">The field that says which role or department, or null for total playtime.</param>
/// <param name="Seconds">The time as written in YAML.</param>
/// <param name="Note">The time in hours, for the comment.</param>
public sealed record PlaytimeLock(string Type, string? Target, string Seconds, string Note);

/// <summary>
/// A loadout group that doesn't exist yet.
/// </summary>
/// <param name="Id">Its id.</param>
/// <param name="NameKey">Text key of its name.</param>
/// <param name="Name">The name players see.</param>
/// <param name="Min">How many items a player has to pick.</param>
/// <param name="Max">How many items a player can pick.</param>
public sealed record NewLoadoutGroup(string Id, string NameKey, string Name, int Min, int Max);

/// <summary>
/// Where a loadout puts its item.
/// </summary>
public enum LoadoutPlace : byte
{
    Worn,
    Hand,
    Stored,
}

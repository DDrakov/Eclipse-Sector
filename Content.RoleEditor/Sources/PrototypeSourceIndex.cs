using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Content.Shared._Eclipse.Roles;
using Content.Shared.CCVar;
using Robust.Shared.Utility;

namespace Content.RoleEditor.Sources;

/// <summary>
/// Knows where prototypes and text live on disk, plus the role data that only exists in server prototypes.
/// </summary>
/// <remarks>
/// Reads the files line by line in the layout this repo uses, where every prototype starts with "- type:".
/// </remarks>
public sealed partial class PrototypeSourceIndex
{
    private const string TextKind = "text";

    private Dictionary<string, IndexedFile> _files = new();
    private readonly Dictionary<(string Kind, string Id), SourceLocation> _locations = new();
    private readonly Dictionary<string, List<MapSlot>> _slots = new();
    private readonly Dictionary<string, List<SpawnMarker>> _markers = new();
    private readonly Dictionary<string, string> _specials = new();

    /// <summary>
    /// Path of the repo's Resources folder, or null when it wasn't found.
    /// </summary>
    public string? Resources { get; } = FindResources();

    /// <summary>
    /// Map slots and spawn markers in the form the role checks need, or null when the files weren't found.
    /// </summary>
    public RoleMapData? Maps { get; private set; }

    /// <summary>
    /// Reads every file that changed since the last call.
    /// </summary>
    public void Refresh()
    {
        if (Resources == null)
            return;

        var prototypes = Directory.EnumerateFiles(
            Path.Combine(Resources, "Prototypes"), "*.yml", SearchOption.AllDirectories);
        var text = Directory.EnumerateFiles(
            Path.Combine(Resources, "Locale", "en-US"), "*.ftl", SearchOption.AllDirectories);

        var previous = _files;
        _files = prototypes.Concat(text)
            .AsParallel()
            .Select(path => ReadIfChanged(path, previous))
            .ToDictionary(file => file.Path);

        Rebuild();
    }

    /// <summary>
    /// Finds a prototype's file and line.
    /// </summary>
    /// <param name="kind">The prototype type as written in YAML, such as "job".</param>
    /// <param name="id">The prototype's id.</param>
    public SourceLocation? FindPrototype(string kind, string id)
    {
        return _locations.TryGetValue((kind, id), out var location) ? location : null;
    }

    /// <summary>
    /// Finds the file and line of an English text key.
    /// </summary>
    public SourceLocation? FindText(string key)
    {
        return FindPrototype(TextKind, key);
    }

    /// <summary>
    /// Every map or station that has a slot for the job.
    /// </summary>
    public IReadOnlyList<MapSlot> GetSlots(string job)
    {
        return _slots.TryGetValue(job, out var slots) ? slots : [];
    }

    /// <summary>
    /// Every spawn marker entity for the job.
    /// </summary>
    public IReadOnlyList<SpawnMarker> GetMarkers(string job)
    {
        return _markers.TryGetValue(job, out var markers) ? markers : [];
    }

    /// <summary>
    /// The job's "special" block as written in YAML, because the client doesn't load that field.
    /// </summary>
    public string? GetSpecial(string job)
    {
        return _specials.GetValueOrDefault(job);
    }

    private static string? FindResources()
    {
        // The tool runs from bin/Content.RoleEditor, so the repo is somewhere above it.
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var resources = Path.Combine(dir.FullName, "Resources");
            if (Directory.Exists(Path.Combine(resources, "Prototypes")))
                return resources;
        }

        return null;
    }

    private static IndexedFile ReadIfChanged(string path, Dictionary<string, IndexedFile> previous)
    {
        previous.TryGetValue(path, out var old);

        try
        {
            var modified = File.GetLastWriteTimeUtc(path);
            if (old != null && old.Modified == modified)
                return old;

            var file = new IndexedFile(path, modified);
            if (path.EndsWith(".ftl", StringComparison.OrdinalIgnoreCase))
                ReadText(file);
            else
                ReadPrototypes(file);

            return file;
        }
        catch (IOException)
        {
            // An editor may still be saving it. The default time makes the next refresh try again.
            return new IndexedFile(path, default);
        }
    }

    private static void ReadText(IndexedFile file)
    {
        var number = 0;
        foreach (var line in File.ReadLines(file.Path))
        {
            number++;
            var match = TextKeyRegex().Match(line);
            if (match.Success)
                file.Entries.Add((TextKind, match.Groups[1].Value, number));
        }
    }

    private static void ReadPrototypes(IndexedFile file)
    {
        string? kind = null;
        string? id = null;
        var start = 0;
        var number = 0;
        var slotIndent = -1;
        StringBuilder? special = null;

        foreach (var line in File.ReadLines(file.Path))
        {
            number++;

            var trimmed = line.TrimStart();
            if (trimmed.Length == 0 || trimmed[0] == '#')
                continue;

            if (line[0] == '-')
            {
                kind = line.StartsWith("- type:", StringComparison.Ordinal) ? GetValue(line) : null;
                id = null;
                start = number;
                slotIndent = -1;
                special = null;
                continue;
            }

            if (kind == null)
                continue;

            if (id == null)
            {
                if (line.StartsWith("  id:", StringComparison.Ordinal))
                {
                    id = GetValue(line);
                    file.Entries.Add((kind, id, start));
                }

                continue;
            }

            switch (kind)
            {
                case "job":
                    ReadSpecial(file, id, line, ref special);
                    break;

                case "gameMapPool" when id == CCVars.GameMapPool.DefaultValue && trimmed.StartsWith("- ", StringComparison.Ordinal):
                    file.RotationMaps.Add(StripComment(trimmed[2..]));
                    break;

                case "gameMap":
                case "entity":
                    ReadSlot(file, id, line, trimmed, number, ref slotIndent);
                    if (trimmed.StartsWith("job_id:", StringComparison.Ordinal))
                        file.Markers.Add((GetValue(trimmed), id, number));
                    break;
            }
        }
    }

    private static void ReadSpecial(IndexedFile file, string id, string line, ref StringBuilder? special)
    {
        if (line.StartsWith("  special:", StringComparison.Ordinal))
        {
            special = new StringBuilder();
            return;
        }

        if (special == null)
            return;

        // A new field at job level ends the block, list items may sit at the same indent.
        if (!line.StartsWith("  -", StringComparison.Ordinal) && !line.StartsWith("   ", StringComparison.Ordinal))
        {
            special = null;
            return;
        }

        special.AppendLine(line[2..].TrimEnd());
        file.Specials[id] = special.ToString().TrimEnd();
    }

    private static void ReadSlot(
        IndexedFile file,
        string id,
        string line,
        string trimmed,
        int number,
        ref int slotIndent)
    {
        var indent = line.Length - trimmed.Length;

        if (trimmed.StartsWith("availableJobs:", StringComparison.Ordinal))
        {
            slotIndent = indent;
            return;
        }

        if (slotIndent < 0)
            return;

        if (indent <= slotIndent)
        {
            slotIndent = -1;
            return;
        }

        var match = SlotRegex().Match(trimmed);
        if (match.Success)
        {
            file.Slots.Add((match.Groups[1].Value,
                id,
                int.Parse(match.Groups[2].Value),
                int.Parse(match.Groups[3].Value),
                number));
        }
    }

    private void Rebuild()
    {
        _locations.Clear();
        _slots.Clear();
        _markers.Clear();
        _specials.Clear();

        var files = _files.Values.OrderBy(f => f.Path, StringComparer.Ordinal).ToList();
        var rotation = files.SelectMany(f => f.RotationMaps).ToHashSet();

        foreach (var file in files)
        {
            foreach (var (kind, id, line) in file.Entries)
            {
                _locations.TryAdd((kind, id), Locate(file, line));
            }

            foreach (var (job, map, roundStart, lateJoin, line) in file.Slots)
            {
                _slots.GetOrNew(job)
                    .Add(new MapSlot(map, rotation.Contains(map), roundStart, lateJoin, Locate(file, line)));
            }

            foreach (var (job, entity, line) in file.Markers)
            {
                _markers.GetOrNew(job).Add(new SpawnMarker(entity, Locate(file, line)));
            }

            foreach (var (job, special) in file.Specials)
            {
                _specials[job] = special;
            }
        }

        Maps = new RoleMapData(
            _slots.Where(p => p.Value.Any(s => s.InRotation)).Select(p => p.Key).ToHashSet(),
            _markers.Keys.ToHashSet());
    }

    private SourceLocation Locate(IndexedFile file, int line)
    {
        var relative = Path.GetRelativePath(Resources!, file.Path).Replace('\\', '/');
        return new SourceLocation(file.Path, relative, line);
    }

    private static string GetValue(string line)
    {
        return StripComment(line[(line.IndexOf(':') + 1)..]);
    }

    private static string StripComment(string value)
    {
        var comment = value.IndexOf(" #", StringComparison.Ordinal);
        if (comment != -1)
            value = value[..comment];

        return value.Trim().Trim('"', '\'');
    }

    [GeneratedRegex(@"^([A-Za-z][\w-]*)\s*=")]
    private static partial Regex TextKeyRegex();

    [GeneratedRegex(@"^(\w+):\s*\[\s*(-?\d+)\s*,\s*(-?\d+)\s*\]")]
    private static partial Regex SlotRegex();

    /// <summary>
    /// What was found in one file, kept until the file changes.
    /// </summary>
    private sealed class IndexedFile(string path, DateTime modified)
    {
        public readonly string Path = path;
        public readonly DateTime Modified = modified;
        public readonly List<(string Kind, string Id, int Line)> Entries = new();
        public readonly List<(string Job, string Map, int RoundStart, int LateJoin, int Line)> Slots = new();
        public readonly List<(string Job, string Entity, int Line)> Markers = new();
        public readonly List<string> RotationMaps = new();
        public readonly Dictionary<string, string> Specials = new();
    }
}

/// <summary>
/// A line in a file of this repo.
/// </summary>
/// <param name="FullPath">Path on this computer.</param>
/// <param name="RelativePath">Path inside the Resources folder, for display.</param>
/// <param name="Line">Line number, starting at 1.</param>
public readonly record struct SourceLocation(string FullPath, string RelativePath, int Line)
{
    public override string ToString()
    {
        return $"{RelativePath}:{Line}";
    }
}

/// <summary>
/// A map or station that offers slots for a job.
/// </summary>
/// <param name="Map">Id of the map or station.</param>
/// <param name="InRotation">Whether the map can be picked for a normal round.</param>
/// <param name="RoundStart">Slots at round start, -1 for unlimited.</param>
/// <param name="LateJoin">Slots after round start, -1 for unlimited.</param>
/// <param name="Source">Where the slot is set.</param>
public readonly record struct MapSlot(
    string Map,
    bool InRotation,
    int RoundStart,
    int LateJoin,
    SourceLocation Source);

/// <summary>
/// An entity that marks where a job spawns on a map.
/// </summary>
/// <param name="Entity">Id of the marker entity.</param>
/// <param name="Source">Where the marker's job is set.</param>
public readonly record struct SpawnMarker(string Entity, SourceLocation Source);

using System.IO;
using System.Linq;
using System.Text;
using Content.RoleEditor.Sources;
using Robust.Client.Timing;
using Robust.Shared.Prototypes;

namespace Content.RoleEditor.Editing;

/// <summary>
/// Holds edits that aren't saved yet, and loads them into the game so the window shows them right away.
/// </summary>
/// <remarks>
/// Prototype edits show immediately. Text edits show after saving, because the game only reads text from files.
/// </remarks>
public sealed class EditSession(
    IPrototypeManager prototypes,
    IClientGameTiming timing,
    PrototypeSourceIndex sources)
{
    /// <summary>
    /// Stands in for the reason in change markers until the developer gives one when saving.
    /// </summary>
    private const string ReasonToken = "<reason>";

    private const string InheritedMarker = $"# Eclipse: {ReasonToken}";

    private static readonly UTF8Encoding Encoding = new(false, true);

    private readonly Dictionary<string, OpenFile> _files = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The files each edit touched, as they were before it.
    /// </summary>
    private readonly Stack<Dictionary<string, string?>> _undo = new();

    public PrototypeSourceIndex Sources => sources;

    /// <summary>
    /// Whether prototypes are being reloaded because of an edit, rather than a file that changed on disk.
    /// </summary>
    public bool Applying { get; private set; }

    public bool CanUndo => _undo.Count > 0;

    public bool Dirty => _files.Values.Any(f => f.Dirty);

    /// <summary>
    /// Whether saving needs a reason, because inherited files get a marker on every changed line.
    /// </summary>
    public bool NeedsReason => _files.Values.Any(f => f.Dirty && f.Text?.Contains(ReasonToken) == true);

    /// <summary>
    /// Every file that differs from the one on disk.
    /// </summary>
    /// <param name="reason">Text for the change markers.</param>
    public List<FileChange> GetChanges(string reason)
    {
        return _files.Where(p => p.Value.Dirty)
            .OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase)
            .Select(p => new FileChange(p.Key,
                Path.GetRelativePath(sources.Resources!, p.Key).Replace('\\', '/'),
                p.Value.Original,
                p.Value.Text?.Replace(ReasonToken, CleanReason(reason))))
            .ToList();
    }

    /// <summary>
    /// Makes an edit and loads the result. When anything goes wrong, everything stays as it was.
    /// </summary>
    public bool TryEdit(Action<EditBatch> edit, out string? error)
    {
        // Drops files that changed on disk, so the edit starts from what is there now.
        FindConflicts();

        var batch = new EditBatch(this);
        try
        {
            edit(batch);
        }
        catch (EditException e)
        {
            error = e.Message;
            return false;
        }

        var changed = batch.Texts.Where(p => p.Value != GetText(p.Key)).ToDictionary(p => p.Key, p => p.Value);
        if (changed.Count == 0)
        {
            error = null;
            return true;
        }

        var before = changed.Keys.ToDictionary(path => path, GetText);
        if (!TryApply(changed, out error))
            return false;

        _undo.Push(before);
        return true;
    }

    /// <summary>
    /// Takes back the last edit, also when it was saved already. The files change when saving again.
    /// </summary>
    public bool TryUndo(out string? error)
    {
        error = null;
        return _undo.TryPop(out var before) && TryApply(before, out error);
    }

    /// <summary>
    /// Goes back to what is on disk.
    /// </summary>
    public bool TryDiscard(out string? error)
    {
        var original = _files.Where(p => p.Value.Dirty).ToDictionary(p => p.Key, p => p.Value.Original);
        if (!TryApply(original, out error))
            return false;

        _undo.Clear();
        _files.Clear();
        return true;
    }

    /// <summary>
    /// Writes every changed file. When one fails, the ones already written are put back.
    /// </summary>
    public bool TrySave(string reason, out string? error)
    {
        var conflicts = FindConflicts();
        if (conflicts.Count > 0)
        {
            error = Loc.GetString("role-editor-save-conflict", ("files", string.Join(", ", conflicts)));
            return false;
        }

        var changes = GetChanges(reason);
        var written = new List<FileChange>();
        try
        {
            foreach (var change in changes)
            {
                written.Add(change);
                Write(change.FullPath, change.After);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            error = Restore(written)
                ? Loc.GetString("role-editor-save-failed", ("error", e.Message))
                : Loc.GetString("role-editor-save-half", ("error", e.Message));
            return false;
        }

        foreach (var change in changes)
        {
            var file = _files[change.FullPath];
            file.Original = change.After;
            file.Text = change.After;
        }

        error = null;
        return true;
    }

    /// <summary>
    /// Lists files with unsaved edits that something else changed on disk, and forgets the ones without edits.
    /// </summary>
    public List<string> FindConflicts()
    {
        var conflicts = new List<string>();
        foreach (var (path, file) in _files.ToArray())
        {
            string? disk;
            try
            {
                disk = Read(path, out _);
            }
            catch (EditException)
            {
                disk = null;
            }

            if (disk == file.Original)
                continue;

            if (file.Dirty)
            {
                conflicts.Add(Path.GetFileName(path));
                continue;
            }

            // Undoing would throw away what the other program wrote.
            _files.Remove(path);
            _undo.Clear();
        }

        return conflicts;
    }

    /// <summary>
    /// The current text of a file including unsaved edits, or null when there is no such file.
    /// </summary>
    public string? GetText(string path)
    {
        return Open(path).Text;
    }

    /// <summary>
    /// The unsaved text of a key, or null when it has none.
    /// </summary>
    public string? GetUnsavedText(string key)
    {
        return _files.Where(p => p.Value is { Dirty: true, Text: not null } && IsText(p.Key))
            .Select(p => new FluentText(p.Value.Text!).Get(key))
            .FirstOrDefault(t => t != null);
    }

    /// <summary>
    /// Finds the file a prototype is in, including unsaved copies.
    /// </summary>
    public string? FindPrototype(string kind, string id)
    {
        return FindFile(sources.FindPrototype(kind, id),
            (path, text) => !IsText(path) && YamlPrototypeText.GetPrototypes(text).Contains((kind, id)));
    }

    /// <summary>
    /// Finds the file a text key is in, including unsaved moves.
    /// </summary>
    public string? FindText(string key)
    {
        return FindFile(sources.FindText(key), (path, text) => IsText(path) && new FluentText(text).Get(key) != null);
    }

    /// <summary>
    /// The marker for changed lines in a file, or null when the file is ours and needs none.
    /// </summary>
    public static string? GetMarker(string path)
    {
        return IsOurs(path) ? null : InheritedMarker;
    }

    /// <summary>
    /// Whether a file is in the _Eclipse folder.
    /// </summary>
    public static bool IsOurs(string path)
    {
        return path.Replace('\\', '/').Contains("/_Eclipse/");
    }

    private string? FindFile(SourceLocation? source, Func<string, string, bool> contains)
    {
        // Edited files go first, because an edit may have moved it out of the file on disk.
        foreach (var (path, file) in _files)
        {
            if (file.Text != null && contains(path, file.Text))
                return path;
        }

        return source is { } location && !_files.ContainsKey(location.FullPath) ? location.FullPath : null;
    }

    private OpenFile Open(string path)
    {
        if (_files.TryGetValue(path, out var file))
            return file;

        CheckPath(path);
        var text = Read(path, out var hasBom);
        if (text != null && TextLines.IsMixed(text))
            throw new EditException($"{Path.GetFileName(path)} mixes Windows and Unix line endings. Fix that first.");

        file = new OpenFile { Original = text, Text = text, HasBom = hasBom };
        _files[path] = file;
        return file;
    }

    private void CheckPath(string path)
    {
        if (sources.Resources is not { } resources)
            throw new EditException(Loc.GetString("role-editor-no-resources"));

        var relative = Path.GetRelativePath(resources, path).Replace('\\', '/');
        var allowed = relative.StartsWith("Prototypes/", StringComparison.Ordinal) && relative.EndsWith(".yml")
                      || relative.StartsWith("Locale/en-US/", StringComparison.Ordinal) && IsText(relative);
        if (!allowed)
            throw new EditException($"{relative} is not a file this tool may write.");
    }

    private static bool IsText(string path)
    {
        return path.EndsWith(".ftl", StringComparison.OrdinalIgnoreCase);
    }

    private static string? Read(string path, out bool hasBom)
    {
        hasBom = false;
        try
        {
            if (!File.Exists(path))
                return null;

            var bytes = File.ReadAllBytes(path);
            hasBom = bytes.AsSpan().StartsWith(System.Text.Encoding.UTF8.Preamble);
            var start = hasBom ? System.Text.Encoding.UTF8.Preamble.Length : 0;
            return Encoding.GetString(bytes, start, bytes.Length - start);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            throw new EditException($"Could not read {Path.GetFileName(path)}: {e.Message}");
        }
    }

    private void Write(string path, string? text)
    {
        if (text == null)
        {
            // Only happens when undoing a file this tool made, conflicts were already checked.
            File.Delete(path);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var bytes = Encoding.GetBytes(text);
        if (_files.TryGetValue(path, out var file) && file.HasBom)
            bytes = [.. System.Text.Encoding.UTF8.Preamble, .. bytes];

        File.WriteAllBytes(path, bytes);
    }

    private bool Restore(List<FileChange> written)
    {
        var restored = true;
        foreach (var change in written)
        {
            try
            {
                Write(change.FullPath, change.Before);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                restored = false;
            }
        }

        return restored;
    }

    private static string CleanReason(string reason)
    {
        return reason.ReplaceLineEndings(" ").Trim();
    }

    private bool TryApply(Dictionary<string, string?> texts, out string? error)
    {
        var before = texts.Keys.ToDictionary(path => path, GetText);
        SetTexts(texts);

        if (TryLoad(before, texts, out error))
            return true;

        SetTexts(before);
        TryLoad(texts, before, out _);
        return false;
    }

    private void SetTexts(Dictionary<string, string?> texts)
    {
        foreach (var (path, text) in texts)
        {
            Open(path).Text = text;
        }
    }

    /// <summary>
    /// Replaces the prototypes of one version of the files with those of another.
    /// </summary>
    private bool TryLoad(Dictionary<string, string?> from, Dictionary<string, string?> to, out string? error)
    {
        error = null;

        // Text files hold no prototypes, so there is nothing to load until they are saved.
        if (to.Keys.All(IsText))
            return true;

        Applying = true;
        try
        {
            var changed = new Dictionary<Type, HashSet<string>>();
            var existing = new HashSet<(string Kind, string Id)>();
            var kept = new HashSet<(string Kind, string Id)>();

            foreach (var (path, text) in to)
            {
                if (IsText(path))
                    continue;

                existing.UnionWith(YamlPrototypeText.GetPrototypes(from[path] ?? string.Empty));
                if (string.IsNullOrWhiteSpace(text))
                    continue;

                kept.UnionWith(YamlPrototypeText.GetPrototypes(text));
                prototypes.LoadString(text, true, changed);
            }

            foreach (var (kind, id) in existing.Except(kept))
            {
                prototypes.RemoveString($"- type: {kind}\n  id: {id}");
            }

            var old = changed.SelectMany(p => p.Value.Select(id => (Kind: p.Key, Id: id)))
                .ToDictionary(p => p, p => prototypes.TryIndex(p.Kind, p.Id, out var instance) ? instance : null);

            // The engine does the same when a file changes on disk, or systems complain about unpredicted changes.
            using (timing.StartStateApplicationArea())
            {
                prototypes.ReloadPrototypes(changed);
            }

            // Prototypes that can't be read are only logged by the engine, and keep their old instance.
            var broken = old.Where(p => p.Value != null
                                        && prototypes.TryIndex(p.Key.Kind, p.Key.Id, out var instance)
                                        && ReferenceEquals(instance, p.Value))
                .Select(p => p.Key.Id)
                .Concat(kept.Except(existing).Where(p => !IsLoaded(p.Kind, p.Id)).Select(p => p.Id))
                .ToList();
            if (broken.Count == 0)
                return true;

            error = Loc.GetString("role-editor-edit-broken", ("ids", string.Join(", ", broken)));
            return false;
        }
        catch (Exception e)
        {
            error = Loc.GetString("role-editor-edit-failed", ("error", e.InnerException?.Message ?? e.Message));
            return false;
        }
        finally
        {
            Applying = false;
        }
    }

    private bool IsLoaded(string kind, string id)
    {
        return prototypes.TryGetKindType(kind, out var type) && prototypes.TryIndex(type, id, out _);
    }

    /// <summary>
    /// A file as it is on disk and as it is with the edits. Null means it doesn't exist.
    /// </summary>
    private sealed class OpenFile
    {
        public string? Original;
        public string? Text;
        public bool HasBom;

        public bool Dirty => Text != Original;
    }
}

/// <summary>
/// A file that saving would change.
/// </summary>
/// <param name="FullPath">Path on this computer.</param>
/// <param name="RelativePath">Path inside the Resources folder, for display.</param>
/// <param name="Before">The text on disk, or null for a new file.</param>
/// <param name="After">The text to write, or null to delete the file.</param>
public readonly record struct FileChange(string FullPath, string RelativePath, string? Before, string? After);

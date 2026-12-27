using System.IO;
using System.Linq;

namespace Content.RoleEditor.Editing;

/// <summary>
/// The changes that belong to one edit, which are applied and undone together.
/// </summary>
public sealed class EditBatch(EditSession session)
{
    /// <summary>
    /// Fork folders without an underscore. Files in them move to _Eclipse without that part of the path.
    /// </summary>
    private static readonly string[] OldForkFolders = ["nyanotrasen", "deltav", "simplestation14"];

    /// <summary>
    /// The new text per file.
    /// </summary>
    public readonly Dictionary<string, string?> Texts = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Changes a prototype in the file it is in.
    /// </summary>
    public void Prototype(string kind, string id, Action<YamlPrototypeText> change)
    {
        var path = FindPrototype(kind, id)
                   ?? throw new EditException($"The file with {kind} {id} was not found.");

        var yaml = new YamlPrototypeText(GetText(path)!, kind, id, EditSession.GetMarker(path));
        change(yaml);
        Texts[path] = yaml.ToString();
    }

    /// <summary>
    /// Adds a copy of a prototype to the end of one of our files, making the file when it is missing.
    /// </summary>
    /// <param name="kind">The prototype type as written in YAML.</param>
    /// <param name="id">The prototype to copy.</param>
    /// <param name="newId">Id of the copy, which must not exist yet.</param>
    /// <param name="target">File inside the Resources folder, or null for the same place under _Eclipse.</param>
    public void CopyPrototype(string kind, string id, string newId, string? target = null)
    {
        if (FindPrototype(kind, newId) != null)
            throw new EditException($"A {kind} named {newId} already exists.");

        var source = FindPrototype(kind, id)
                     ?? throw new EditException($"The file with {kind} {id} was not found.");
        var text = GetText(source)!;
        var path = target != null ? GetFullPath(target) : GetOurPath(source);

        Append(path, new YamlPrototypeText(text, kind, id).Copy(newId), TextLines.GetNewline(text));
    }

    /// <summary>
    /// Adds a new prototype to the end of one of our files, making the file when it is missing.
    /// </summary>
    /// <param name="kind">The prototype type as written in YAML.</param>
    /// <param name="id">Its id, which must not exist yet.</param>
    /// <param name="lines">Its YAML.</param>
    /// <param name="target">File inside the Resources folder.</param>
    public void AddPrototype(string kind, string id, IEnumerable<string> lines, string target)
    {
        if (FindPrototype(kind, id) != null)
            throw new EditException($"A {kind} named {id} already exists.");

        Append(GetFullPath(target), lines, Environment.NewLine);
    }

    /// <summary>
    /// Whether a prototype exists, counting the ones this edit adds.
    /// </summary>
    public bool HasPrototype(string kind, string id)
    {
        return FindPrototype(kind, id) != null;
    }

    /// <summary>
    /// Changes the text players see for a key.
    /// </summary>
    /// <remarks>
    /// A key in an inherited file moves to the same place under _Eclipse, because a key may only exist once.
    /// </remarks>
    /// <param name="key">The text key.</param>
    /// <param name="value">The new text.</param>
    /// <param name="newKeyFile">File inside the Resources folder for a key that doesn't exist yet.</param>
    public void Text(string key, string value, string newKeyFile)
    {
        var source = FindText(key);
        var target = source == null ? GetFullPath(newKeyFile) : GetOurPath(source);

        if (source != null && source != target)
        {
            var old = new FluentText(GetText(source)!);
            old.Remove(key);
            Texts[source] = old.ToString();
        }

        var newline = source == null ? Environment.NewLine : TextLines.GetNewline(GetText(source)!);
        var text = new FluentText(GetText(target) ?? newline);
        text.Set(key, value);
        Texts[target] = text.ToString();
    }

    private void Append(string path, IEnumerable<string> prototype, string newline)
    {
        // A new file starts out as one empty line, which also gives it the right line endings.
        var lines = new TextLines(GetText(path) ?? newline);
        lines.Append(prototype, true);
        Texts[path] = lines.ToString();
    }

    private string? GetText(string path)
    {
        return Texts.TryGetValue(path, out var text) ? text : session.GetText(path);
    }

    private string? FindPrototype(string kind, string id)
    {
        return Texts.FirstOrDefault(p => p.Value != null
                                         && p.Key.EndsWith(".yml", StringComparison.OrdinalIgnoreCase)
                                         && YamlPrototypeText.GetPrototypes(p.Value).Contains((kind, id))).Key
               ?? session.FindPrototype(kind, id);
    }

    private string? FindText(string key)
    {
        return session.FindText(key);
    }

    private string GetFullPath(string relative)
    {
        var resources = session.Sources.Resources
                        ?? throw new EditException(Loc.GetString("role-editor-no-resources"));
        return Path.GetFullPath(Path.Combine(resources, relative));
    }

    /// <summary>
    /// The place under _Eclipse for content from this file, or the file itself when it is there already.
    /// </summary>
    private string GetOurPath(string path)
    {
        if (EditSession.IsOurs(path))
            return path;

        var parts = Path.GetRelativePath(GetFullPath("."), path).Replace('\\', '/').Split('/').ToList();
        var root = parts[0] == "Locale" ? 2 : 1;

        if (parts[root].StartsWith('_') || OldForkFolders.Contains(parts[root].ToLowerInvariant()))
            parts.RemoveAt(root);

        parts.Insert(root, "_Eclipse");
        return GetFullPath(string.Join('/', parts));
    }
}

#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Content.RoleEditor.Editing;

/// <summary>
/// Changes single fields of one prototype in a YAML file and leaves every other character alone.
/// </summary>
/// <remarks>
/// Works on lines, because writing YAML through a serializer drops comments and reformats the file.
/// It knows the layout this repo uses, and throws <see cref="EditException"/> on anything else.
/// </remarks>
public sealed partial class YamlPrototypeText
{
    private const int FieldIndent = 2;
    private const string MarkerStart = "# Eclipse";

    /// <summary>
    /// Lists that must stay in the file when they are empty, because the game requires the field.
    /// </summary>
    private static readonly string[] RequiredLists = ["loadouts"];

    private readonly TextLines _text;
    private readonly string _kind;
    private readonly string _id;
    private readonly string? _marker;

    private List<string> Lines => _text.Lines;

    /// <param name="text">The whole file.</param>
    /// <param name="kind">The prototype type as written in YAML, such as "job".</param>
    /// <param name="id">The prototype's id.</param>
    /// <param name="marker">Comment to put on changed lines, or null for files that don't need one.</param>
    public YamlPrototypeText(string text, string kind, string id, string? marker = null)
    {
        _text = new TextLines(text);
        _kind = kind;
        _id = id;
        _marker = marker;

        if (FindBlock(Lines, kind, id) == null)
            throw new EditException($"No {kind} named {id} was found in the file.");
    }

    public override string ToString()
    {
        return _text.ToString();
    }

    /// <summary>
    /// Every prototype in a file, as type and id.
    /// </summary>
    public static IEnumerable<(string Kind, string Id)> GetPrototypes(string text)
    {
        string? kind = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith('-'))
            {
                kind = GetKind(line);
            }
            else if (kind != null && line.StartsWith("  id:", StringComparison.Ordinal))
            {
                yield return (kind, Unquote(SplitValue(line, KeyEnd(line)).Value));
                kind = null;
            }
        }
    }

    /// <summary>
    /// Whether the prototype sets this field itself, instead of getting it from a parent or a default.
    /// </summary>
    public bool HasField(params string[] path)
    {
        return FindPath(path) != null;
    }

    /// <summary>
    /// The items of a list as written, without quotes and comments. Empty when the field isn't there.
    /// </summary>
    public List<string> GetItems(params string[] path)
    {
        return FindPath(path) is { } field
            ? GetItemSpans(field).Select(s => Unquote(SplitItem(s.Start).Value)).ToList()
            : new List<string>();
    }

    /// <summary>
    /// Sets a single value, adding the field and the ones above it when they are missing.
    /// </summary>
    /// <param name="path">Field names from the outside in.</param>
    /// <param name="value">An id, a number, true or false.</param>
    /// <param name="note">Comment that explains the value, such as "10 hrs".</param>
    public void SetValue(string[] path, string value, string? note = null)
    {
        CheckValue(value);

        if (FindPath(path) is not { } field)
        {
            InsertField(path[..^1], $"{path[^1]}: {value}{BuildComment(string.Empty, note, _marker)}");
            return;
        }

        if (field.End > field.Key + 1)
            throw new EditException($"{string.Join('.', path)} of {_id} is not a single value.");

        ReplaceValue(field.Key, KeyEnd(Lines[field.Key]), value, note);
    }

    /// <summary>
    /// Deletes a field, and the one above it when that is left empty.
    /// </summary>
    public void RemoveField(params string[] path)
    {
        if (FindPath(path) is not { } field)
            throw new EditException($"{_id} doesn't set {string.Join('.', path)} itself, so it can't be removed here.");

        Lines.RemoveRange(field.Key, field.End - field.Key);

        if (path.Length > 1 && FindPath(path[..^1]) is { } parent && parent.End == parent.Key + 1)
            RemoveField(path[..^1]);
    }

    /// <summary>
    /// Adds an item to the end of a list, adding the list when it is missing.
    /// </summary>
    /// <param name="path">Field names from the outside in.</param>
    /// <param name="item">The item's value, followed by its own fields if it has any.</param>
    public void AddItem(string[] path, params YamlLine[] item)
    {
        if (FindPath(path) is not { } field)
        {
            InsertField(path[..^1], $"{path[^1]}:{ShortMarker()}");
            field = FindPath(path)!.Value;
        }

        ClearEmptyValue(field.Key);

        var hasItems = field.End > field.Key + 1;
        var indent = hasItems ? GetItemIndent(field) : IndentOf(Lines[field.Key]);
        var index = hasItems ? field.End : field.Key + 1;

        for (var i = 0; i < item.Length; i++)
        {
            var start = new string(' ', indent) + (i == 0 ? "- " : "  ");
            var comment = BuildComment(string.Empty, item[i].Note, i == 0 ? _marker : ShortMarker().Trim());
            Lines.Insert(index + i, $"{start}{item[i].Text}{comment}");
        }
    }

    /// <summary>
    /// Deletes the first item with this value from a list.
    /// </summary>
    public void RemoveItem(string[] path, string value)
    {
        RemoveItemAt(path, FindItem(path, value));
    }

    /// <summary>
    /// Deletes an item from a list, and the list when it is left empty.
    /// </summary>
    public void RemoveItemAt(string[] path, int index)
    {
        var span = GetItem(path, index);
        Lines.RemoveRange(span.Start, span.End - span.Start);

        if (GetItemSpans(FindPath(path)!.Value).Count > 0)
            return;

        if (!RequiredLists.Contains(path[^1]))
        {
            RemoveField(path);
            return;
        }

        var key = FindPath(path)!.Value.Key;
        var (head, _, tail) = SplitValue(Lines[key], KeyEnd(Lines[key]));
        Lines[key] = $"{head.TrimEnd()} []{BuildComment(tail, null, _marker)}";
    }

    /// <summary>
    /// Replaces the first item with this value.
    /// </summary>
    public void ReplaceItem(string[] path, string value, string newValue)
    {
        CheckValue(newValue);
        var line = GetItem(path, FindItem(path, value)).Start;
        ReplaceValue(line, ItemEnd(Lines[line]), newValue, null);
    }

    /// <summary>
    /// Moves an item to another place in its list.
    /// </summary>
    public void MoveItem(string[] path, int from, int to)
    {
        if (from == to)
            return;

        var source = GetItem(path, from);
        var target = GetItem(path, to);
        var lines = Lines.GetRange(source.Start, source.End - source.Start);

        var (head, value, tail) = SplitItem(source.Start);
        lines[0] = $"{head}{value}{BuildComment(tail, null, _marker)}";

        if (from < to)
        {
            Lines.InsertRange(target.End, lines);
            Lines.RemoveRange(source.Start, lines.Count);
        }
        else
        {
            Lines.RemoveRange(source.Start, lines.Count);
            Lines.InsertRange(target.Start, lines);
        }
    }

    /// <summary>
    /// Throws when a list item isn't the expected one, which means the file and the game disagree on the order.
    /// </summary>
    public void CheckItem(string[] path, int index, string expected)
    {
        var items = GetItems(path);
        if (index >= items.Count || items[index] != expected)
            throw new EditException($"{string.Join('.', path)} of {_id} isn't laid out as expected. Edit it in the file.");
    }

    /// <summary>
    /// Sets a single value inside a list item, such as the time of a requirement.
    /// </summary>
    public void SetItemValue(string[] path, int index, string name, string value, string? note = null)
    {
        CheckValue(value);

        var item = GetItem(path, index);
        var fields = new Span(item.Start + 1, item.End);
        if (FindField(fields, ChildIndent(fields), name) is not { } field || field.End > field.Key + 1)
            throw new EditException($"{name} was not found in {string.Join('.', path)} of {_id}. Edit it in the file.");

        ReplaceValue(field.Key, KeyEnd(Lines[field.Key]), value, note);
    }

    /// <summary>
    /// The prototype's lines under a new id, without comment lines and Eclipse markers.
    /// </summary>
    public List<string> Copy(string newId)
    {
        CheckValue(newId);

        var block = FindBlock(Lines, _kind, _id)!.Value;
        var copy = new List<string>();
        for (var i = block.Start; i < block.End; i++)
        {
            if (!IsContent(Lines[i]))
                continue;

            var line = Lines[i];
            var marker = line.IndexOf(MarkerStart, StringComparison.Ordinal);
            if (marker > 0)
                line = line[..marker].TrimEnd();

            copy.Add(IndentOf(line) == FieldIndent && HasKey(line, "id") ? $"  id: {newId}" : line);
        }

        return copy;
    }

    #region Finding lines

    private static Span? FindBlock(List<string> lines, string kind, string id)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            if (!lines[i].StartsWith('-') || GetKind(lines[i]) != kind)
                continue;

            var end = i + 1;
            var found = false;
            for (var j = i + 1; j < lines.Count && !lines[j].StartsWith('-'); j++)
            {
                if (!IsContent(lines[j]))
                    continue;

                end = j + 1;
                if (IndentOf(lines[j]) == FieldIndent && HasKey(lines[j], "id"))
                    found |= Unquote(SplitValue(lines[j], KeyEnd(lines[j])).Value) == id;
            }

            if (found)
                return new Span(i, end);
        }

        return null;
    }

    private Field? FindPath(string[] path)
    {
        var block = FindBlock(Lines, _kind, _id)!.Value;
        var span = new Span(block.Start + 1, block.End);
        var indent = FieldIndent;
        Field? field = null;

        foreach (var name in path)
        {
            field = FindField(span, indent, name);
            if (field is not { } found)
                return null;

            span = new Span(found.Key + 1, found.End);
            indent = ChildIndent(span);
        }

        return field;
    }

    private Field? FindField(Span span, int indent, string name)
    {
        for (var i = span.Start; i < span.End; i++)
        {
            if (!IsContent(Lines[i]) || IndentOf(Lines[i]) != indent || !HasKey(Lines[i], name))
                continue;

            var end = i + 1;
            for (var j = i + 1; j < span.End; j++)
            {
                if (!IsContent(Lines[j]))
                    continue;

                // List items may sit at the same indent as their key.
                var childIndent = IndentOf(Lines[j]);
                if (childIndent < indent || childIndent == indent && !IsItem(Lines[j]))
                    break;

                end = j + 1;
            }

            return new Field(i, end);
        }

        return null;
    }

    private int ChildIndent(Span span)
    {
        for (var i = span.Start; i < span.End; i++)
        {
            if (IsContent(Lines[i]))
                return IndentOf(Lines[i]);
        }

        return -1;
    }

    private int GetItemIndent(Field field)
    {
        var indent = ChildIndent(new Span(field.Key + 1, field.End));
        var first = Lines.Skip(field.Key + 1).First(IsContent);
        if (!IsItem(first))
            throw new EditException($"{Lines[field.Key].Trim()} of {_id} is not a list.");

        return indent;
    }

    private List<Span> GetItemSpans(Field field)
    {
        var spans = new List<Span>();
        var inline = SplitValue(Lines[field.Key], KeyEnd(Lines[field.Key])).Value;
        if (inline.Length > 0 && inline != "[]")
            throw new EditException($"{Lines[field.Key].Trim()} of {_id} is written on one line. Edit it in the file.");

        if (field.End == field.Key + 1)
            return spans;

        var indent = GetItemIndent(field);
        for (var i = field.Key + 1; i < field.End; i++)
        {
            if (!IsContent(Lines[i]))
                continue;

            // Comments between two items stay where they are when an item is moved or deleted.
            if (IndentOf(Lines[i]) == indent)
                spans.Add(new Span(i, i + 1));
            else
                spans[^1] = new Span(spans[^1].Start, i + 1);
        }

        return spans;
    }

    private Span GetItem(string[] path, int index)
    {
        if (FindPath(path) is { } field && GetItemSpans(field) is var spans && index >= 0 && index < spans.Count)
            return spans[index];

        throw new EditException($"{string.Join('.', path)} of {_id} has no such item in this file.");
    }

    private int FindItem(string[] path, string value)
    {
        var index = GetItems(path).IndexOf(value);
        if (index == -1)
            throw new EditException($"{value} isn't listed in {string.Join('.', path)} of {_id} itself.");

        return index;
    }

    #endregion

    #region Changing lines

    private void InsertField(string[] parent, string line)
    {
        if (parent.Length == 0)
        {
            Lines.Insert(FindBlock(Lines, _kind, _id)!.Value.End, new string(' ', FieldIndent) + line);
            return;
        }

        if (FindPath(parent) is not { } field)
        {
            InsertField(parent[..^1], $"{parent[^1]}:{ShortMarker()}");
            field = FindPath(parent)!.Value;
        }

        ClearEmptyValue(field.Key);

        var hasChildren = field.End > field.Key + 1;
        var indent = hasChildren
            ? ChildIndent(new Span(field.Key + 1, field.End))
            : IndentOf(Lines[field.Key]) + FieldIndent;
        Lines.Insert(hasChildren ? field.End : field.Key + 1, new string(' ', indent) + line);
    }

    /// <summary>
    /// Turns "field: []" into "field:" so items can follow, and refuses other values on the same line.
    /// </summary>
    private void ClearEmptyValue(int key)
    {
        var (head, value, tail) = SplitValue(Lines[key], KeyEnd(Lines[key]));
        if (value.Length == 0)
            return;

        if (value is not ("[]" or "{}"))
            throw new EditException($"{Lines[key].Trim()} of {_id} is written on one line. Edit it in the file.");

        Lines[key] = head.TrimEnd() + tail;
    }

    private void ReplaceValue(int index, int valueStart, string value, string? note)
    {
        var (head, old, tail) = SplitValue(Lines[index], valueStart);
        if (old.Length > 0 && "[{|>&*!".Contains(old[0]))
            throw new EditException($"{Lines[index].Trim()} of {_id} is not a single value.");

        if (old.Length > 1 && old[0] is '"' or '\'' && value != "\"\"")
            value = $"{old[0]}{value}{old[0]}";

        Lines[index] = $"{(old.Length == 0 ? head.TrimEnd() + " " : head)}{value}{BuildComment(tail, note, _marker)}";
    }

    private string ShortMarker()
    {
        return _marker == null ? string.Empty : $" {MarkerStart}";
    }

    /// <summary>
    /// Updates the comment after a value: keeps what others wrote, and replaces our marker and old hour counts.
    /// </summary>
    private static string BuildComment(string tail, string? note, string? marker)
    {
        if (string.IsNullOrEmpty(note) && string.IsNullOrEmpty(marker))
            return tail.StartsWith('#') ? $" {tail}" : tail;

        var comment = tail.Trim();
        if (!string.IsNullOrEmpty(marker))
        {
            var old = comment.IndexOf(MarkerStart, StringComparison.Ordinal);
            if (old != -1)
                comment = comment[..old].TrimEnd();
        }

        if (!string.IsNullOrEmpty(note))
            comment = $"# {note} {HoursRegex().Replace(comment, string.Empty).Trim()}".TrimEnd();

        if (!string.IsNullOrEmpty(marker))
            comment = $"{comment} {marker}".TrimStart();

        return comment.Length == 0 ? string.Empty : $" {comment}";
    }

    private static void CheckValue(string value)
    {
        if (value != "\"\"" && !ValueRegex().IsMatch(value))
            throw new EditException($"\"{value}\" can't be used as a value.");
    }

    #endregion

    #region Reading a line

    private static bool IsContent(string line)
    {
        var trimmed = line.AsSpan().TrimStart();
        return trimmed.Length > 0 && trimmed[0] != '#';
    }

    private static bool IsItem(string line)
    {
        var trimmed = line.AsSpan().Trim();
        return trimmed.StartsWith("- ") || trimmed.SequenceEqual("-");
    }

    private static int IndentOf(string line)
    {
        return line.Length - line.TrimStart(' ').Length;
    }

    private static bool HasKey(string line, string name)
    {
        var rest = line.AsSpan().TrimStart();
        return rest.StartsWith(name, StringComparison.Ordinal)
               && rest.Length > name.Length
               && rest[name.Length] == ':'
               && (rest.Length == name.Length + 1 || char.IsWhiteSpace(rest[name.Length + 1]));
    }

    private static int KeyEnd(string line)
    {
        return line.IndexOf(':') + 1;
    }

    private static int ItemEnd(string line)
    {
        return line.IndexOf('-') + 1;
    }

    private static string? GetKind(string line)
    {
        return line.StartsWith("- type:", StringComparison.Ordinal)
            ? Unquote(SplitValue(line, KeyEnd(line)).Value)
            : null;
    }

    private (string Head, string Value, string Tail) SplitItem(int index)
    {
        return SplitValue(Lines[index], ItemEnd(Lines[index]));
    }

    /// <summary>
    /// Splits a line into what comes before its value, the value, and the comment with the space before it.
    /// </summary>
    private static (string Head, string Value, string Tail) SplitValue(string line, int start)
    {
        while (start < line.Length && line[start] == ' ')
        {
            start++;
        }

        var end = start;
        if (start < line.Length && line[start] is '"' or '\'')
            end = Math.Max(start, line.IndexOf(line[start], start + 1));

        while (end < line.Length && (line[end] != '#' || line[end - 1] != ' '))
        {
            end++;
        }

        var value = line[start..end].TrimEnd();
        return (line[..start], value, line[(start + value.Length)..]);
    }

    private static string Unquote(string value)
    {
        return value.Length > 1 && value[0] is '"' or '\'' && value[^1] == value[0] ? value[1..^1] : value;
    }

    [GeneratedRegex(@"^[\w.\-]+$")]
    private static partial Regex ValueRegex();

    [GeneratedRegex(@"^#\s*[\d.,]+\s*(h|hrs?|hours?)\b\.?")]
    private static partial Regex HoursRegex();

    #endregion

    /// <summary>
    /// Lines from <paramref name="Start"/> up to, but not including, <paramref name="End"/>.
    /// </summary>
    private readonly record struct Span(int Start, int End);

    /// <summary>
    /// The line with a field's name, and the line after its last value.
    /// </summary>
    private readonly record struct Field(int Key, int End);
}

/// <summary>
/// A line to add to a file.
/// </summary>
/// <param name="Text">The line without indent.</param>
/// <param name="Note">Comment that explains the value, such as "10 hrs".</param>
public readonly record struct YamlLine(string Text, string? Note = null)
{
    public static implicit operator YamlLine(string text)
    {
        return new YamlLine(text);
    }
}

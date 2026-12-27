#nullable enable
using System;
using System.Collections.Generic;

namespace Content.RoleEditor.Editing;

/// <summary>
/// Changes single keys of a Fluent text file and leaves every other character alone.
/// </summary>
public sealed class FluentText(string text)
{
    private readonly TextLines _text = new(text);

    private List<string> Lines => _text.Lines;

    public override string ToString()
    {
        return _text.ToString();
    }

    /// <summary>
    /// The text of a key, or null when the file doesn't have it.
    /// </summary>
    public string? Get(string key)
    {
        if (Find(key) is not { } range)
            return null;

        var first = Lines[range.Start];
        var parts = new List<string> { first[(first.IndexOf('=') + 1)..].Trim() };
        for (var i = range.Start + 1; i < range.End; i++)
        {
            parts.Add(Lines[i].Trim());
        }

        return string.Join('\n', parts).Trim();
    }

    /// <summary>
    /// Sets the text of a key, adding it to the end of the file when it is missing.
    /// </summary>
    public void Set(string key, string value)
    {
        value = value.Trim();

        // Braces are code in Fluent, and these keys are plain names and descriptions.
        if (value.Length == 0 || value.IndexOfAny(['{', '}', '\n', '\r']) != -1)
            throw new EditException("Text can't be empty, and can't contain { } or line breaks.");

        var line = $"{key} = {value}";
        if (Find(key) is not { } range)
        {
            _text.Append([line], false);
            return;
        }

        Lines.RemoveRange(range.Start, range.End - range.Start);
        Lines.Insert(range.Start, line);
    }

    /// <summary>
    /// Deletes a key.
    /// </summary>
    public void Remove(string key)
    {
        if (Find(key) is not { } range)
            throw new EditException($"The text {key} was not found.");

        Lines.RemoveRange(range.Start, range.End - range.Start);
    }

    private (int Start, int End)? Find(string key)
    {
        for (var i = 0; i < Lines.Count; i++)
        {
            if (!Lines[i].StartsWith(key, StringComparison.Ordinal)
                || !Lines[i].AsSpan(key.Length).TrimStart().StartsWith("="))
            {
                continue;
            }

            // Indented lines continue the text, also after a blank line.
            var end = i + 1;
            for (var j = i + 1; j < Lines.Count; j++)
            {
                if (string.IsNullOrWhiteSpace(Lines[j]))
                    continue;

                if (!char.IsWhiteSpace(Lines[j][0]) && Lines[j][0] != '}')
                    break;

                end = j + 1;
            }

            return (i, end);
        }

        return null;
    }
}

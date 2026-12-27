#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Content.RoleEditor.Editing;

/// <summary>
/// Splits a file into lines and joins them back without changing a single character.
/// </summary>
public sealed class TextLines
{
    private const string Windows = "\r\n";
    private const string Unix = "\n";

    public readonly List<string> Lines;

    private readonly string _newline;

    public TextLines(string text)
    {
        // Joining would silently rewrite the odd lines out, so refuse those files.
        if (IsMixed(text))
            throw new EditException("The file mixes Windows and Unix line endings. Fix that first.");

        _newline = GetNewline(text);
        Lines = text.Split(_newline).ToList();
    }

    /// <summary>
    /// Whether some lines end the Windows way and others the Unix way.
    /// </summary>
    public static bool IsMixed(string text)
    {
        var rest = text.Replace(Windows, string.Empty);
        return rest.Contains('\r') || rest.Contains('\n') && rest.Length != text.Length;
    }

    /// <summary>
    /// The index after the last line that isn't blank.
    /// </summary>
    public int ContentEnd
    {
        get
        {
            var end = Lines.Count;
            while (end > 0 && string.IsNullOrWhiteSpace(Lines[end - 1]))
            {
                end--;
            }

            return end;
        }
    }

    /// <summary>
    /// Adds lines to the end of the file, which always ends with a newline afterwards.
    /// </summary>
    public void Append(IEnumerable<string> lines, bool blankLineBefore)
    {
        var end = ContentEnd;
        Lines.RemoveRange(end, Lines.Count - end);

        if (blankLineBefore && end > 0)
            Lines.Add(string.Empty);

        Lines.AddRange(lines);
        Lines.Add(string.Empty);
    }

    public override string ToString()
    {
        return string.Join(_newline, Lines);
    }

    /// <summary>
    /// The newline a file uses, for giving a new file the same one.
    /// </summary>
    public static string GetNewline(string text)
    {
        return text.Contains(Windows) ? Windows : Unix;
    }
}

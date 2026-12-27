#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Content.RoleEditor.Editing;

/// <summary>
/// Compares two versions of a file line by line.
/// </summary>
public static class LineDiff
{
    /// <summary>
    /// Lists the changed lines with a few unchanged ones around them. Null entries stand for skipped lines.
    /// </summary>
    public static List<DiffLine?> Compare(string before, string after, int context = 3)
    {
        var all = CompareAll(SplitLines(before), SplitLines(after));
        var result = new List<DiffLine?>();
        var last = -1;

        for (var i = 0; i < all.Count; i++)
        {
            var from = Math.Max(0, i - context);
            var count = Math.Min(all.Count - 1, i + context) - from + 1;
            if (!all.GetRange(from, count).Any(l => l.Change != DiffChange.Same))
                continue;

            if (i != last + 1)
                result.Add(null);

            result.Add(all[i]);
            last = i;
        }

        return result;
    }

    private static string[] SplitLines(string text)
    {
        return text.Length == 0 ? [] : text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
    }

    /// <summary>
    /// Myers' algorithm, which is quick when only a few lines differ, however long the file is.
    /// </summary>
    private static List<DiffLine> CompareAll(string[] a, string[] b)
    {
        var max = a.Length + b.Length;
        var furthest = new int[2 * max + 3];
        var history = new List<int[]>();

        for (var edits = 0; edits <= max; edits++)
        {
            history.Add(furthest[(max - edits)..(max + edits + 3)]);

            for (var diagonal = -edits; diagonal <= edits; diagonal += 2)
            {
                var index = max + 1 + diagonal;
                var x = diagonal == -edits || diagonal != edits && furthest[index - 1] < furthest[index + 1]
                    ? furthest[index + 1]
                    : furthest[index - 1] + 1;

                while (x < a.Length && x - diagonal < b.Length && a[x] == b[x - diagonal])
                {
                    x++;
                }

                furthest[index] = x;
                if (x >= a.Length && x - diagonal >= b.Length)
                    return Backtrack(a, b, history);
            }
        }

        return new List<DiffLine>();
    }

    private static List<DiffLine> Backtrack(string[] a, string[] b, List<int[]> history)
    {
        var result = new List<DiffLine>();
        var x = a.Length;
        var y = b.Length;

        for (var edits = history.Count - 1; edits >= 0; edits--)
        {
            // Each entry holds the diagonals from -edits - 1 to edits + 1.
            var furthest = history[edits];
            var center = edits + 1;
            var diagonal = x - y;
            var previous = diagonal == -edits
                           || diagonal != edits && furthest[center + diagonal - 1] < furthest[center + diagonal + 1]
                ? diagonal + 1
                : diagonal - 1;

            var previousX = edits == 0 ? 0 : furthest[center + previous];
            var previousY = edits == 0 ? 0 : previousX - previous;

            while (x > previousX && y > previousY)
            {
                result.Add(new DiffLine(DiffChange.Same, a[--x]));
                y--;
            }

            if (edits == 0)
                break;

            if (x == previousX)
                result.Add(new DiffLine(DiffChange.Added, b[--y]));
            else
                result.Add(new DiffLine(DiffChange.Removed, a[--x]));
        }

        result.Reverse();
        return result;
    }
}

/// <summary>
/// A line of a comparison.
/// </summary>
public readonly record struct DiffLine(DiffChange Change, string Text);

/// <summary>
/// What happened to a line.
/// </summary>
public enum DiffChange : byte
{
    Same,
    Added,
    Removed,
}

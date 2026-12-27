using Content.Client._Eclipse.Stylesheets;
using Content.Client._Eclipse.UserInterface;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;
using static Robust.Client.UserInterface.Control;

namespace Content.RoleEditor.UI;

/// <summary>
/// Adds the rows every tab is made of, so they all look the same.
/// </summary>
public static class EditorRows
{
    public static void AddHeader(this BoxContainer rows, string key)
    {
        rows.AddChild(new EclipseSectionHeader
        {
            Text = Loc.GetString(key),
            Margin = new Thickness(0, 10, 0, 4),
        });
    }

    /// <summary>
    /// Adds a "name: value" row. The value wraps when it is long.
    /// </summary>
    public static void AddDetail(this BoxContainer rows, string name, string value, Color? color = null)
    {
        var row = new EclipseDetailRow { Key = name };
        if (color == null)
            row.SetValue(value);
        else
            row.SetValueMarkup($"[color={color.Value.ToHex()}]{FormattedMessage.EscapeText(value)}[/color]");

        rows.AddChild(row);
    }

    /// <summary>
    /// Adds a line of plain text that wraps when it is long.
    /// </summary>
    public static void AddText(this BoxContainer rows, string text, Color? color = null)
    {
        var label = new RichTextLabel { HorizontalExpand = true };
        label.SetMessage(FormattedMessage.FromUnformatted(text), color);
        rows.AddChild(label);
    }

    /// <summary>
    /// Adds a line of text with buttons after it.
    /// </summary>
    /// <param name="rows">Where to add the row.</param>
    /// <param name="text">The text, already translated.</param>
    /// <param name="actions">Text key and action of every button.</param>
    public static void AddActions(this BoxContainer rows, string text, params (string Key, Action Action)[] actions)
    {
        rows.AddActions(text, EclipsePalette.Aluminium200, text, actions);
    }

    /// <summary>
    /// Adds a line of colored text with buttons after it.
    /// </summary>
    public static void AddActions(
        this BoxContainer rows,
        string text,
        Color color,
        string tooltip,
        params (string Key, Action Action)[] actions)
    {
        var row = CreateRow();
        row.AddChild(new Label
        {
            Text = text,
            ToolTip = tooltip,
            MouseFilter = MouseFilterMode.Stop,
            ClipText = true,
            HorizontalExpand = text.Length > 0,
            FontColorOverride = color,
        });

        foreach (var (key, action) in actions)
        {
            var button = new Button { Text = Loc.GetString(key) };
            button.OnPressed += _ => action();
            row.AddChild(button);
        }

        rows.AddChild(row);
    }

    /// <summary>
    /// Adds a text box that takes effect on Enter or its button.
    /// </summary>
    /// <param name="rows">Where to add the row.</param>
    /// <param name="key">Text key of the label.</param>
    /// <param name="value">The current value.</param>
    /// <param name="onSet">Gets the new value.</param>
    public static void AddEdit(this BoxContainer rows, string key, string value, Action<string> onSet)
    {
        var edit = new LineEdit { Text = value, HorizontalExpand = true };
        edit.OnTextEntered += args => onSet(args.Text);

        var set = new Button { Text = Loc.GetString("role-editor-set") };
        set.OnPressed += _ => onSet(edit.Text);

        rows.AddLabeled(key, edit, set);
    }

    /// <summary>
    /// Adds controls with a label in front.
    /// </summary>
    /// <param name="rows">Where to add the row.</param>
    /// <param name="key">Text key of the label.</param>
    /// <param name="controls">The controls to add.</param>
    public static void AddLabeled(this BoxContainer rows, string key, params Control[] controls)
    {
        var row = CreateRow();
        row.AddChild(new Label
        {
            Text = Loc.GetString(key),
            MinWidth = 110,
            FontColorOverride = EclipsePalette.PhosphorDim,
        });

        foreach (var control in controls)
        {
            row.AddChild(control);
        }

        rows.AddChild(row);
    }

    /// <summary>
    /// Adds a text box for a whole number. Anything else is ignored.
    /// </summary>
    public static void AddNumberEdit(this BoxContainer rows, string key, int value, Action<int> onSet)
    {
        rows.AddEdit(key,
            value.ToString(),
            text =>
            {
                if (int.TryParse(text, out var number))
                    onSet(number);
            });
    }

    private static BoxContainer CreateRow()
    {
        return new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 6,
            HorizontalExpand = true,
        };
    }
}

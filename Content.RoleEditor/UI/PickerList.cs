using System.Linq;
using Content.Client._Eclipse.Stylesheets;
using Robust.Client.UserInterface.Controls;

namespace Content.RoleEditor.UI;

/// <summary>
/// A search box with a list under it to pick one entry from.
/// </summary>
public sealed class PickerList : BoxContainer
{
    /// <summary>
    /// More rows than this are slow to build, and nobody reads them.
    /// </summary>
    private const int MaxShown = 100;

    /// <summary>
    /// Raised with the id of the entry that was clicked.
    /// </summary>
    public event Action<string>? OnPicked;

    private readonly LineEdit _search;
    private readonly BoxContainer _rows;

    private List<PickerOption> _options = new();

    public PickerList()
    {
        Orientation = LayoutOrientation.Vertical;
        SeparationOverride = 6;
        HorizontalExpand = true;
        VerticalExpand = true;

        _search = new LineEdit { PlaceHolder = Loc.GetString("role-editor-picker-search") };
        _search.OnTextChanged += _ => RefreshRows();

        _rows = new BoxContainer { Orientation = LayoutOrientation.Vertical, HorizontalExpand = true };
        var scroll = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false };
        scroll.AddChild(_rows);

        AddChild(_search);
        AddChild(scroll);
    }

    public void SetOptions(IEnumerable<PickerOption> options)
    {
        _options = options.OrderBy(o => o.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        RefreshRows();
    }

    public void FocusSearch()
    {
        _search.GrabKeyboardFocus();
    }

    private void RefreshRows()
    {
        _rows.RemoveAllChildren();

        var search = _search.Text.Trim();
        var found = _options.Where(o => o.Id.Contains(search, StringComparison.OrdinalIgnoreCase)
                                        || o.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase))
            .ToList();

        foreach (var option in found.Take(MaxShown))
        {
            var text = option.Name == option.Id
                ? option.Id
                : Loc.GetString("role-editor-item", ("name", option.Name), ("id", option.Id));
            var button = new Button { ToolTip = text, HorizontalExpand = true };
            // The style centers a button's own text, which cuts off the start of long names.
            button.AddChild(new Label { Text = text, ClipText = true });
            button.OnPressed += _ => OnPicked?.Invoke(option.Id);
            _rows.AddChild(button);
        }

        if (found.Count == 0)
        {
            _rows.AddText(Loc.GetString("role-editor-picker-none"), EclipsePalette.Aluminium400);
        }
        else if (found.Count > MaxShown)
        {
            _rows.AddText(Loc.GetString("role-editor-picker-more", ("count", found.Count - MaxShown)),
                EclipsePalette.Aluminium400);
        }
    }
}

/// <summary>
/// An entry of a <see cref="PickerList"/>.
/// </summary>
public readonly record struct PickerOption(string Id, string Name);

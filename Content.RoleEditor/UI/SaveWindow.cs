using System.Numerics;
using Content.Client._Eclipse.Stylesheets;
using Content.RoleEditor.Editing;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.RoleEditor.UI;

/// <summary>
/// Shows every line that saving would change. Nothing is written before its button is pressed.
/// </summary>
public sealed class SaveWindow : DefaultWindow
{
    private readonly EditSession _session;
    private readonly LineEdit _reason;
    private readonly Button _save;
    private readonly BoxContainer _rows;
    private readonly bool _blocked;

    /// <param name="session">The edits to save.</param>
    /// <param name="errors">Problems the edits caused, which block saving.</param>
    /// <param name="onSave">Gets the reason for the change markers.</param>
    public SaveWindow(EditSession session, IReadOnlyCollection<string> errors, Action<string> onSave)
    {
        _session = session;
        _blocked = errors.Count > 0;

        Title = Loc.GetString("role-editor-save-title");
        SetSize = new Vector2(900, 600);

        var content = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 6,
        };
        Contents.AddChild(content);

        foreach (var error in errors)
        {
            content.AddText(Loc.GetString("role-editor-save-blocked", ("error", error)), EclipsePalette.DangerOnDark);
        }

        _rows = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, HorizontalExpand = true };
        var scroll = new ScrollContainer { VerticalExpand = true };
        scroll.AddChild(_rows);
        content.AddChild(scroll);

        _reason = new LineEdit
        {
            PlaceHolder = Loc.GetString("role-editor-save-reason"),
            ToolTip = Loc.GetString("role-editor-save-reason-tooltip"),
            HorizontalExpand = true,
            Visible = session.NeedsReason,
        };
        _reason.OnTextChanged += _ => RefreshSave();
        _reason.OnTextEntered += _ => RefreshDiff();
        _reason.OnFocusExit += _ => RefreshDiff();

        _save = new Button { Text = Loc.GetString("role-editor-save-confirm") };
        _save.OnPressed += _ =>
        {
            Close();
            onSave(_reason.Text);
        };

        var bottom = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 6,
        };
        bottom.AddChild(_reason);
        bottom.AddChild(_save);
        content.AddChild(bottom);

        RefreshDiff();
        RefreshSave();
    }

    private void RefreshSave()
    {
        _save.Disabled = _blocked || _session.NeedsReason && string.IsNullOrWhiteSpace(_reason.Text);
    }

    private void RefreshDiff()
    {
        _rows.RemoveAllChildren();

        foreach (var change in _session.GetChanges(_reason.Text))
        {
            var title = change.Before == null ? "role-editor-save-new"
                : change.After == null ? "role-editor-save-deleted"
                : "role-editor-save-changed";
            _rows.AddChild(new Label
            {
                Text = Loc.GetString(title, ("path", change.RelativePath)),
                FontColorOverride = EclipsePalette.PhosphorHot,
                Margin = new Thickness(0, 8, 0, 2),
            });

            foreach (var line in LineDiff.Compare(change.Before ?? string.Empty, change.After ?? string.Empty))
            {
                AddLine(line);
            }
        }
    }

    private void AddLine(DiffLine? line)
    {
        var (sign, color) = line?.Change switch
        {
            DiffChange.Added => ("+ ", EclipsePalette.SafeOnDark),
            DiffChange.Removed => ("- ", EclipsePalette.DangerOnDark),
            DiffChange.Same => ("  ", EclipsePalette.Aluminium400),
            _ => ("...", EclipsePalette.Aluminium600),
        };
        _rows.AddChild(new Label { Text = sign + line?.Text, FontColorOverride = color });
    }
}

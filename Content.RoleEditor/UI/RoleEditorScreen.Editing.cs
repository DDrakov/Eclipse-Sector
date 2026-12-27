using System.Linq;
using Content.RoleEditor.Editing;
using Content.Shared._Eclipse.Roles;

namespace Content.RoleEditor.UI;

public sealed partial class RoleEditorScreen
{
    private EditSession _session = default!;

    /// <summary>
    /// Errors that were there before the edits, which don't block saving.
    /// </summary>
    private readonly HashSet<string> _knownErrors = new();

    private void InitializeEditing()
    {
        _session = new EditSession(_prototypes, _timing, _data.Sources);
        _data.Session = _session;
        _data.Edit = MakeEdit;
        _data.ShowError = ShowEditError;
        _data.Highlight = HighlightGear;

        EditCheck.OnToggled += args =>
        {
            _data.Editing = args.Pressed;
            RefreshTab();
        };
        UndoButton.OnPressed += _ => Finish(_session.TryUndo(out var error), error);
        DiscardButton.OnPressed += _ => Finish(_session.TryDiscard(out var error), error);
        SaveButton.OnPressed += _ => new SaveWindow(_session, GetNewErrors(), Save).OpenCentered();
    }

    private void MakeEdit(Action<EditBatch> edit)
    {
        Finish(_session.TryEdit(edit, out var error), error);
    }

    private void Save(string reason)
    {
        // The window with the errors may have been open while more was edited.
        var errors = GetNewErrors();
        if (errors.Count > 0)
        {
            ShowEditError(Loc.GetString("role-editor-save-blocked", ("error", errors[0])));
            return;
        }

        var saved = _session.TrySave(reason, out var error);
        if (saved)
            _localization.ReloadLocalizations();

        Finish(saved, error, true);
    }

    /// <summary>
    /// Shows the result of an edit, or why it didn't happen.
    /// </summary>
    private void Finish(bool success, string? error, bool readFiles = false)
    {
        if (success)
            RefreshAll(readFiles);
        else if (error != null)
            ShowEditError(error);
    }

    private void RefreshEditing()
    {
        EditNotices.RemoveAllChildren();

        var conflicts = _session.FindConflicts();
        if (conflicts.Count > 0)
            ShowEditError(Loc.GetString("role-editor-save-conflict", ("files", string.Join(", ", conflicts))));

        var changes = _session.GetChanges(string.Empty).Count;
        UndoButton.Disabled = !_session.CanUndo;
        DiscardButton.Disabled = changes == 0;
        SaveButton.Disabled = changes == 0;
        SaveButton.Text = changes == 0
            ? Loc.GetString("role-editor-save")
            : Loc.GetString("role-editor-save-count", ("count", changes));
    }

    private void ShowEditError(string error)
    {
        EditNotices.RemoveAllChildren();
        EditNotices.AddChild(CreateErrorLabel(error));
    }

    private void RememberErrors()
    {
        _knownErrors.Clear();
        _knownErrors.UnionWith(GetErrors());
    }

    private List<string> GetNewErrors()
    {
        return GetErrors().Where(e => !_knownErrors.Contains(e)).ToList();
    }

    private IEnumerable<string> GetErrors()
    {
        return _data.Issues.SelectMany(p => p.Value
            .Where(i => i.Severity == RoleAuditSeverity.Error)
            .Select(i => $"{p.Key}: {i.Message}"));
    }
}

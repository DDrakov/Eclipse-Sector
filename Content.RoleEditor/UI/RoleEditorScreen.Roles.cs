using System.Linq;
using Content.Client._Eclipse.Stylesheets;
using Content.Shared._Eclipse.Roles;
using Content.Shared.Roles;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.RoleEditor.UI;

public sealed partial class RoleEditorScreen
{
    /// <summary>
    /// Rebuilds the role list from the departments, in the same order as the character editor.
    /// </summary>
    private void RefreshRoleList()
    {
        RoleList.RemoveAllChildren();
        _data.ListedJobs.Clear();

        var group = new ButtonGroup();
        var listed = new HashSet<string>();

        var departments = _prototypes.EnumeratePrototypes<DepartmentPrototype>().ToList();
        departments.Sort(DepartmentUIComparer.Instance);

        foreach (var department in departments)
        {
            var jobs = new List<JobPrototype>();
            foreach (var id in department.Roles)
            {
                if (_prototypes.TryIndex(id, out var job))
                    jobs.Add(job);
            }

            listed.UnionWith(jobs.Select(j => j.ID));
            AddRoles(Loc.GetString(department.Name), department.Color, jobs, department, group);
        }

        var orphans = _prototypes.EnumeratePrototypes<JobPrototype>().Where(j => !listed.Contains(j.ID)).ToList();
        AddRoles(Loc.GetString("role-editor-no-department"), EclipsePalette.Aluminium400, orphans, null, group);
    }

    private void AddRoles(
        string title,
        Color color,
        List<JobPrototype> jobs,
        DepartmentPrototype? department,
        ButtonGroup group)
    {
        jobs.Sort(JobUIComparer.Instance);

        var headerAdded = false;
        foreach (var job in jobs)
        {
            var hiddenReason = GetHiddenReason(job, department);
            if (hiddenReason != null && !ShowHiddenCheck.Pressed)
                continue;

            // The search only narrows the buttons, the tabs still compare every role.
            if (!_data.ListedJobs.Contains(job))
                _data.ListedJobs.Add(job);

            if (!MatchesSearch(job))
                continue;

            if (!headerAdded)
            {
                RoleList.AddChild(new Label
                {
                    Text = title,
                    FontColorOverride = color,
                    Margin = new Thickness(4, 8, 0, 2),
                });
                headerAdded = true;
            }

            var button = new Button
            {
                Text = hiddenReason == null
                    ? job.LocalizedName
                    : Loc.GetString("role-editor-hidden-suffix", ("name", job.LocalizedName)),
                ToolTip = hiddenReason == null ? job.ID : $"{job.ID}\n{hiddenReason}",
                ToggleMode = true,
                Group = group,
                HorizontalExpand = true,
                ClipText = true,
                Pressed = _selectedJob?.Id == job.ID,
            };

            if (_data.Issues.GetValueOrDefault(job.ID)?.Any(i => i.Severity == RoleAuditSeverity.Error) == true)
            {
                button.Label.FontColorOverride = EclipsePalette.DangerOnDark;
                button.ToolTip += $"\n{Loc.GetString("role-editor-has-errors")}";
            }

            button.OnPressed += _ =>
            {
                _selectedJob = job.ID;
                RefreshRole();
            };
            RoleList.AddChild(button);
        }
    }

    private bool MatchesSearch(JobPrototype job)
    {
        var search = SearchEdit.Text.Trim();
        return search.Length == 0
               || job.ID.Contains(search, StringComparison.OrdinalIgnoreCase)
               || job.LocalizedName.Contains(search, StringComparison.CurrentCultureIgnoreCase);
    }

    /// <summary>
    /// Why players don't see this role under this department in the character editor, or null if they do.
    /// </summary>
    private static string? GetHiddenReason(JobPrototype job, DepartmentPrototype? department)
    {
        if (department == null)
            return Loc.GetString("role-editor-hidden-no-department");

        if (department.EditorHidden)
            return Loc.GetString("role-editor-hidden-department");

        if (!job.SetPreference)
            return Loc.GetString("role-editor-hidden-preference");

        return job.AdminWhitelist ? Loc.GetString("role-editor-hidden-admin") : null;
    }
}

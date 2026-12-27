using Content.Client._Eclipse.Stylesheets;
using Content.RoleEditor.Sources;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.RoleEditor.UI;

/// <summary>
/// A link to a line in the repo: click the path to open it, or copy it.
/// </summary>
public sealed partial class SourceRow : BoxContainer
{
    [Dependency] private IClipboardManager _clipboard = default!;
    [Dependency] private ILogManager _logs = default!;

    public SourceRow(string title, SourceLocation? source)
    {
        IoCManager.InjectDependencies(this);

        Orientation = LayoutOrientation.Horizontal;
        SeparationOverride = 6;
        HorizontalExpand = true;

        AddChild(new Label
        {
            Text = title,
            SetWidth = 210,
            ClipText = true,
            ToolTip = title,
            MouseFilter = MouseFilterMode.Stop,
            FontColorOverride = EclipsePalette.PhosphorDim,
        });

        if (source is not { } location)
        {
            AddChild(new Label
            {
                Text = Loc.GetString("role-editor-source-missing"),
                FontColorOverride = EclipsePalette.DangerOnDark,
            });
            return;
        }

        var open = new Button
        {
            Text = location.ToString(),
            ToolTip = Loc.GetString("role-editor-source-open", ("path", location.ToString())),
            HorizontalExpand = true,
            ClipText = true,
        };
        open.OnPressed += _ => SourceLauncher.Open(location, _logs.GetSawmill("role-editor"));
        AddChild(open);

        var copy = new Button { Text = Loc.GetString("role-editor-source-copy") };
        copy.OnPressed += _ => _clipboard.SetText($"Resources/{location}");
        AddChild(copy);
    }
}

using System.Numerics;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.RoleEditor.UI;

/// <summary>
/// Asks whether an edit to something several roles use is meant for all of them.
/// </summary>
public sealed class SharedEditWindow : DefaultWindow
{
    public SharedEditWindow(string id, IReadOnlyCollection<string> users, Action onAll, Action onCopy)
    {
        Title = Loc.GetString("role-editor-shared-title");
        SetSize = new Vector2(460, 260);

        var text = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, HorizontalExpand = true };
        text.AddText(Loc.GetString("role-editor-shared-text",
            ("id", id),
            ("count", users.Count),
            ("roles", string.Join(", ", users))));
        var scroll = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false };
        scroll.AddChild(text);

        var content = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 6,
        };
        content.AddChild(scroll);
        content.AddChild(CreateButton("role-editor-shared-copy", onCopy));
        content.AddChild(CreateButton("role-editor-shared-all", onAll));
        Contents.AddChild(content);
    }

    private Button CreateButton(string text, Action action)
    {
        var button = new Button { Text = Loc.GetString(text), ToolTip = Loc.GetString($"{text}-tooltip") };
        button.OnPressed += _ =>
        {
            Close();
            action();
        };
        return button;
    }
}

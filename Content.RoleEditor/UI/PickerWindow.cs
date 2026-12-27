using System.Numerics;
using Robust.Client.UserInterface.CustomControls;

namespace Content.RoleEditor.UI;

/// <summary>
/// A window to pick an id from a searchable list, so nobody has to type one.
/// </summary>
public sealed class PickerWindow : DefaultWindow
{
    private PickerWindow(string title, PickerList list, Action<string> onPicked)
    {
        Title = title;
        SetSize = new Vector2(460, 520);
        Contents.AddChild(list);

        list.OnPicked += id =>
        {
            Close();
            onPicked(id);
        };
    }

    /// <summary>
    /// Opens a picker that closes itself after a pick.
    /// </summary>
    /// <param name="title">Text key of the window title.</param>
    /// <param name="options">What can be picked.</param>
    /// <param name="onPicked">Gets the picked id.</param>
    public static void Show(string title, IEnumerable<PickerOption> options, Action<string> onPicked)
    {
        var list = new PickerList();
        list.SetOptions(options);

        new PickerWindow(Loc.GetString(title), list, onPicked).OpenCentered();
        list.FocusSearch();
    }
}

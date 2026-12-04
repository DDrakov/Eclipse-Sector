using Content.Client._Eclipse.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Eclipse.UserInterface;

/// <summary>
/// A retro console tab: a Hull block with a thin Phosphor outline and Phosphor text.
/// When selected it lights up solid PhosphorHot with dark text.
/// </summary>
/// <remarks>
/// Put several in one <see cref="ButtonGroup"/> so only one is selected at a time:
/// <code>
/// var group = new ButtonGroup();
/// var appearance = new EclipseNavButton { Text = "Appearance", Group = group };
/// appearance.OnPressed += _ =&gt; Tabs.CurrentTab = 0;
/// appearance.Pressed = true;
/// </code>
/// Or in XAML: <c>&lt;eclipseUi:EclipseNavButton Name="AppearanceNav" Text="{Loc 'my-tab'}" /&gt;</c>
/// and set the group from code.
/// </remarks>
public sealed class EclipseNavButton : BaseButton
{
    private readonly StyleBoxFlat _background;
    private readonly Label _label;

    public string? Text
    {
        get => _label.Text;
        set => _label.Text = value;
    }

    public EclipseNavButton()
    {
        MinHeight = 32;
        MinWidth = 96;

        _background = new StyleBoxFlat
        {
            BorderThickness = new Thickness(1),
        };
        _background.SetContentMarginOverride(StyleBox.Margin.Horizontal, 12);

        var panel = new PanelContainer { PanelOverride = _background };
        _label = new Label
        {
            Align = Label.AlignMode.Center,
            VAlign = Label.VAlignMode.Center,
        };
        panel.AddChild(_label);
        AddChild(panel);

        // Set after the fields exist: changing ToggleMode can trigger DrawModeChanged.
        ToggleMode = true;
        DrawModeChanged();
    }

    protected override void DrawModeChanged()
    {
        base.DrawModeChanged();

        switch (DrawMode)
        {
            case DrawModeEnum.Pressed:
                _background.BackgroundColor = EclipsePalette.PhosphorHot;
                _background.BorderColor = EclipsePalette.PhosphorHot;
                _label.FontColorOverride = EclipsePalette.Hull950;
                break;
            case DrawModeEnum.Hover:
                _background.BackgroundColor = EclipsePalette.Hull500;
                _background.BorderColor = EclipsePalette.PhosphorHot;
                _label.FontColorOverride = EclipsePalette.PhosphorGlow;
                break;
            case DrawModeEnum.Disabled:
                _background.BackgroundColor = EclipsePalette.Hull800;
                _background.BorderColor = EclipsePalette.PhosphorTrace;
                _label.FontColorOverride = EclipsePalette.PhosphorTrace;
                break;
            default:
                _background.BackgroundColor = EclipsePalette.Hull600;
                _background.BorderColor = EclipsePalette.PhosphorBase;
                _label.FontColorOverride = EclipsePalette.PhosphorBase;
                break;
        }
    }
}

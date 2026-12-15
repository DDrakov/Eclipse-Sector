using System.Numerics;
using Content.Client._Eclipse.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Eclipse.UserInterface;

/// <summary>
/// A section title with the Phosphor pointer in front, matching <see cref="EclipseDetailRow"/>.
/// </summary>
/// <remarks>
/// <c>&lt;eclipseUi:EclipseSectionHeader Text="{Loc 'my-section'}" /&gt;</c>
/// </remarks>
public sealed class EclipseSectionHeader : BoxContainer
{
    private readonly Label _label;

    public string? Text
    {
        get => _label.Text;
        set => _label.Text = value;
    }

    public EclipseSectionHeader()
    {
        Orientation = LayoutOrientation.Horizontal;
        SeparationOverride = 6;
        HorizontalExpand = true;
        Margin = new Thickness(0, 0, 0, 4);

        AddChild(new PanelContainer
        {
            SetSize = new Vector2(3, 14),
            VerticalAlignment = VAlignment.Center,
            PanelOverride = new StyleBoxFlat { BackgroundColor = EclipsePalette.PhosphorBase },
        });

        _label = new Label
        {
            FontColorOverride = EclipsePalette.PhosphorHot,
            VerticalAlignment = VAlignment.Center,
        };
        AddChild(_label);
    }
}

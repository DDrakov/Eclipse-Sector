using Content.Client._Eclipse.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Eclipse.UserInterface;

/// <summary>
/// A light-weight grouping panel for use inside an <see cref="EclipseBevelStyleBox"/> frame:
/// a slightly raised Hull fill, a 1px PhosphorTrace border and a fixed 8px inner padding, so every section lines up.
/// </summary>
/// <remarks>
/// <code>
/// &lt;eclipseUi:EclipseSectionPanel&gt;
///     &lt;BoxContainer Orientation="Vertical"&gt;
///         &lt;eclipseUi:EclipseSectionHeader Text="{Loc 'my-section'}" /&gt;
///         &lt;!-- content --&gt;
///     &lt;/BoxContainer&gt;
/// &lt;/eclipseUi:EclipseSectionPanel&gt;
/// </code>
/// </remarks>
public sealed class EclipseSectionPanel : PanelContainer
{
    /// <summary>Inner padding on every side, in virtual pixels.</summary>
    public const float Padding = 8f;

    public EclipseSectionPanel()
    {
        HorizontalExpand = true;

        var style = new StyleBoxFlat
        {
            BackgroundColor = EclipsePalette.Hull700,
            BorderColor = EclipsePalette.PhosphorTrace,
            BorderThickness = new Thickness(1),
        };
        style.SetContentMarginOverride(StyleBox.Margin.All, Padding);
        PanelOverride = style;
    }
}

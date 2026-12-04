using System.Numerics;
using Content.Client._Eclipse.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client._Eclipse.UserInterface;

/// <summary>
/// One "label: value" line with a Phosphor-coloured pointer in front, e.g. <c>▌ Name  Dylan Picard</c>.
/// The label is dim, the value bright, so the eye lands on the value.
/// </summary>
/// <remarks>
/// <code>
/// xmlns:eclipseUi="clr-namespace:Content.Client._Eclipse.UserInterface"
///
/// &lt;eclipseUi:EclipseDetailRow Name="NameRow" Key="{Loc 'my-name-label'}" /&gt;
/// </code>
/// <para>Then from code: <c>NameRow.SetValue("Dylan Picard")</c>, <c>SetValueMarkup("[color=red]...[/color]")</c>
/// or <c>SetIcon(texture)</c> to show an icon between the label and the value.</para>
/// </remarks>
public sealed class EclipseDetailRow : BoxContainer
{
    private readonly Label _key;
    private readonly TextureRect _icon;
    private readonly RichTextLabel _value;

    /// <summary>The dim label in front of the value.</summary>
    public string Key
    {
        get => _key.Text ?? string.Empty;
        set => _key.Text = value;
    }

    public EclipseDetailRow()
    {
        Orientation = LayoutOrientation.Horizontal;
        SeparationOverride = 6;
        HorizontalExpand = true;

        var pointer = new PanelContainer
        {
            SetSize = new Vector2(3, 12),
            VerticalAlignment = VAlignment.Center,
            PanelOverride = new StyleBoxFlat { BackgroundColor = EclipsePalette.PhosphorBase },
        };

        _key = new Label
        {
            FontColorOverride = EclipsePalette.PhosphorDim,
            VerticalAlignment = VAlignment.Center,
        };

        _icon = new TextureRect
        {
            TextureScale = new Vector2(2, 2),
            VerticalAlignment = VAlignment.Center,
            Visible = false,
        };

        _value = new RichTextLabel
        {
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Center,
        };

        AddChild(pointer);
        AddChild(_key);
        AddChild(_icon);
        AddChild(_value);
    }

    /// <summary>Sets the value as plain text, in the bright value colour.</summary>
    public void SetValue(string text)
    {
        _value.SetMessage(FormattedMessage.FromUnformatted(text), EclipsePalette.Aluminium50);
    }

    /// <summary>Sets the value from markup; untagged text uses the bright value colour.</summary>
    public void SetValueMarkup(string markup)
    {
        _value.SetMessage(FormattedMessage.FromMarkupPermissive(markup), EclipsePalette.Aluminium50);
    }

    /// <summary>Shows an icon before the value, or hides it when null.</summary>
    public void SetIcon(Texture? texture)
    {
        _icon.Texture = texture;
        _icon.Visible = texture != null;
    }
}

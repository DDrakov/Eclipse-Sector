using Robust.Client.Graphics;

namespace Content.Client._Eclipse.Stylesheets;

/// <summary>
/// Panel style with a framed, recessed look, in the same spirit as the safety deposit box console.
/// Drawn from the outside in:
/// <list type="number">
/// <item>a dark outer ring that seats the panel into its surroundings,</item>
/// <item>a thin dark edge,</item>
/// <item>the metal frame: a touch lighter on the top/left, a touch darker on the bottom/right, so it has depth,</item>
/// <item>a thin dark inner edge,</item>
/// <item>the background, darker than the outside, with a soft shadow along its top/left so it looks sunk in.</item>
/// </list>
/// </summary>
/// <remarks>
/// <para>Use it anywhere a <c>StyleBoxFlat</c> goes. With the defaults:</para>
/// <code>
/// xmlns:eclipse="clr-namespace:Content.Client._Eclipse.Stylesheets"
///
/// &lt;PanelContainer&gt;
///     &lt;PanelContainer.PanelOverride&gt;
///         &lt;eclipse:EclipseBevelStyleBox /&gt;
///     &lt;/PanelContainer.PanelOverride&gt;
///     &lt;!-- content --&gt;
/// &lt;/PanelContainer&gt;
/// </code>
/// <para>Every colour and thickness can be overridden, e.g. a danger-tinted frame:</para>
/// <code>
/// &lt;eclipse:EclipseBevelStyleBox BorderColor="{x:Static eclipse:EclipsePalette.DangerFill}"
///                              HighlightColor="{x:Static eclipse:EclipsePalette.DangerInk}"
///                              ShadowColor="{x:Static eclipse:EclipsePalette.DangerDisabled}" /&gt;
/// </code>
/// <para>Content is kept clear of the frame automatically; add a small <c>Margin</c> on the child for breathing room.</para>
/// </remarks>
public sealed class EclipseBevelStyleBox : StyleBox
{
    /// <summary>Inside fill. Keep it darker than whatever surrounds the panel.</summary>
    public Color BackgroundColor { get; set; } = EclipsePalette.Hull900;

    /// <summary>Dark ring around the outside of the frame.</summary>
    public Color OuterColor { get; set; } = EclipsePalette.Hull600;

    /// <summary>Main colour of the frame.</summary>
    public Color BorderColor { get; set; } = EclipsePalette.Aluminium400;

    /// <summary>Lit side of the frame (top/left). Keep it close to <see cref="BorderColor"/> for a subtle bevel.</summary>
    public Color HighlightColor { get; set; } = Color.InterpolateBetween(EclipsePalette.Aluminium400, EclipsePalette.Aluminium200, 0.45f);

    /// <summary>Shaded side of the frame (bottom/right).</summary>
    public Color ShadowColor { get; set; } = Color.InterpolateBetween(EclipsePalette.Aluminium400, EclipsePalette.Aluminium600, 0.6f);

    /// <summary>The thin dark lines on the outside and inside of the frame.</summary>
    public Color EdgeColor { get; set; } = EclipsePalette.Hull950;

    /// <summary>Shadow cast onto the background by the frame. Use a translucent colour.</summary>
    public Color InnerShadowColor { get; set; } = Color.Black.WithAlpha(0.3f);

    /// <summary>Width of the dark outer ring in virtual pixels. 0 turns it off.</summary>
    public float OuterThickness { get; set; } = 2f;

    /// <summary>Frame thickness in virtual pixels, not counting the 1px edges either side.</summary>
    public float BorderThickness { get; set; } = 3f;

    /// <summary>Width of the lit and shaded lines on the frame, in virtual pixels.</summary>
    public float BevelThickness { get; set; } = 1f;

    /// <summary>Depth of the shadow on the background in virtual pixels. 0 turns it off.</summary>
    public float InnerShadowThickness { get; set; } = 2f;

    public EclipseBevelStyleBox()
    {
    }

    public EclipseBevelStyleBox(EclipseBevelStyleBox other) : base(other)
    {
        BackgroundColor = other.BackgroundColor;
        OuterColor = other.OuterColor;
        BorderColor = other.BorderColor;
        HighlightColor = other.HighlightColor;
        ShadowColor = other.ShadowColor;
        EdgeColor = other.EdgeColor;
        InnerShadowColor = other.InnerShadowColor;
        OuterThickness = other.OuterThickness;
        BorderThickness = other.BorderThickness;
        BevelThickness = other.BevelThickness;
        InnerShadowThickness = other.InnerShadowThickness;
    }

    protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale)
    {
        // Snap to whole physical pixels so the lines stay crisp at any UI scale.
        var px = MathF.Max(1f, MathF.Round(uiScale));
        var outer = MathF.Round(OuterThickness * uiScale);
        var frame = MathF.Max(px, MathF.Round(BorderThickness * uiScale));
        var bevel = Math.Clamp(MathF.Round(BevelThickness * uiScale), px, MathF.Max(px, MathF.Floor(frame / 2f)));
        var shadow = MathF.Round(InnerShadowThickness * uiScale);

        // 1. Outer ring.
        if (outer > 0)
        {
            handle.DrawRect(box, OuterColor);
            box = Shrink(box, outer);
        }

        // 2. Outer edge.
        handle.DrawRect(box, EdgeColor);

        // 3. Frame with a light top/left and dark bottom/right.
        var ring = Shrink(box, px);
        handle.DrawRect(ring, BorderColor);
        DrawBevel(handle, ring, bevel, HighlightColor, ShadowColor);

        // 4. Inner edge.
        var inner = Shrink(ring, frame);
        handle.DrawRect(inner, EdgeColor);

        // 5. Recessed background.
        var bg = Shrink(inner, px);
        if (bg.Width <= 0 || bg.Height <= 0)
            return;

        handle.DrawRect(bg, BackgroundColor);

        if (shadow > 0)
        {
            handle.DrawRect(new UIBox2(bg.Left, bg.Top, bg.Right, bg.Top + shadow), InnerShadowColor);
            handle.DrawRect(new UIBox2(bg.Left, bg.Top + shadow, bg.Left + shadow, bg.Bottom), InnerShadowColor);
        }
    }

    protected override float GetDefaultContentMargin(Margin margin)
    {
        // Outer ring, frame, and the two 1px edges.
        return OuterThickness + BorderThickness + 2f;
    }

    /// <summary>Draws a light top/left and dark bottom/right band of the given width along the inside of the box.</summary>
    private static void DrawBevel(DrawingHandleScreen handle, UIBox2 box, float width, Color topLeft, Color bottomRight)
    {
        // Bottom/right first so the lit bands win the top-right and bottom-left corners, like light from the top-left.
        handle.DrawRect(new UIBox2(box.Left, box.Bottom - width, box.Right, box.Bottom), bottomRight);
        handle.DrawRect(new UIBox2(box.Right - width, box.Top, box.Right, box.Bottom), bottomRight);
        handle.DrawRect(new UIBox2(box.Left, box.Top, box.Right, box.Top + width), topLeft);
        handle.DrawRect(new UIBox2(box.Left, box.Top, box.Left + width, box.Bottom), topLeft);
    }

    private static UIBox2 Shrink(UIBox2 box, float by)
    {
        return new UIBox2(box.Left + by, box.Top + by, box.Right - by, box.Bottom - by);
    }
}

using System.Collections.Generic;
using System.Linq;
using Content.Client.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Eclipse.Stylesheets;

/// <summary>
/// Retro console button styling (flat Hull blocks, thin Phosphor outlines, solid Phosphor when active),
/// layered on top of an existing stylesheet and applied to a single screen only.
/// </summary>
/// <remarks>
/// <para>A control's <see cref="Control.Stylesheet"/> covers it and all of its descendants, including ones
/// added later, so assigning the result to a screen's root restyles every button in that screen and nothing
/// else in the game:</para>
/// <code>
/// Stylesheet = EclipseStylesheet.Create(IoCManager.Resolve&lt;IUserInterfaceManager&gt;().Stylesheet);
/// </code>
/// <para>Style classes it understands, on any <see cref="Button"/>:</para>
/// <list type="bullet">
/// <item>(none): outlined Phosphor button; Phosphor fill when pressed/toggled on.</item>
/// <item><see cref="ClassPrimary"/>: the main action (e.g. Save), always solid Phosphor.</item>
/// <item><see cref="ClassSafe"/>: toggles that read as "on" (e.g. Show clothing), green when on.</item>
/// <item><c>Caution</c> / <c>ButtonColorRed</c>: destructive (e.g. Remove, Delete), red outline.</item>
/// <item><see cref="ClassCard"/>: big list entries like the character slots: quiet fill, outlined when selected.</item>
/// </list>
/// <para>In XAML: <c>&lt;Button StyleClasses="EclipsePrimary" Text="Save" /&gt;</c>.</para>
/// </remarks>
public static class EclipseStylesheet
{
    public const string ClassPrimary = "EclipsePrimary";
    public const string ClassSafe = "EclipseSafe";
    public const string ClassCard = "EclipseCard";

    /// <summary>Font colour for labels inside a <see cref="ClassCard"/> button, by role.</summary>
    public const string ClassCardTitle = "EclipseCardTitle";
    public const string ClassCardSubtitle = "EclipseCardSubtitle";
    public const string ClassCardValue = "EclipseCardValue";

    private static readonly string[] States =
    {
        ContainerButton.StylePseudoClassNormal,
        ContainerButton.StylePseudoClassHover,
        ContainerButton.StylePseudoClassPressed,
        ContainerButton.StylePseudoClassDisabled,
    };

    /// <summary>
    /// Returns <paramref name="baseSheet"/> with its button shape/colour rules replaced by the Eclipse ones.
    /// Everything else (labels, sliders, panels, ...) is kept as is.
    /// </summary>
    public static Stylesheet Create(Stylesheet baseSheet)
    {
        if (baseSheet == null) // Created too early: the stylesheet manager has not built its sheets yet.
            throw new InvalidOperationException("EclipseStylesheet.Create called before the base stylesheet exists.");

        // Several screens share one base sheet; build the Eclipse version once per base.
        if (ReferenceEquals(_cachedBase, baseSheet) && _cached != null)
            return _cached;

        // Drop the base sheet's button box/tint rules so their texture shapes and department colours can't
        // outrank ours by specificity. Label rules, fonts etc. stay.
        var kept = baseSheet.Rules.Where(r => !IsButtonBoxRule(r));
        _cached = new Stylesheet(kept.Concat(Rules()).Concat(ChromeRules()).ToList());
        _cachedBase = baseSheet;
        return _cached;
    }

    private static Stylesheet? _cachedBase;
    private static Stylesheet? _cached;

    private static bool IsButtonBoxRule(StyleRule rule)
    {
        if (rule.Selector is not SelectorElement { ElementType: { } type } element)
            return false;

        if (!typeof(ContainerButton).IsAssignableFrom(type))
            return false;

        if (element.ElementClasses == null || !element.ElementClasses.Contains(ContainerButton.StyleClassButton))
            return false;

        return rule.Properties.Any(p =>
            p.Name == ContainerButton.StylePropertyStyleBox || p.Name == Control.StylePropertyModulateSelf);
    }

    // Per-state colours: (background, border, text).
    private record struct Look(Color Background, Color Border, Color Text);

    private static IEnumerable<StyleRule> Rules()
    {
        // Default: outlined; Phosphor fill when pressed / toggled on.
        foreach (var rule in Variant(null,
                     normal: new(EclipsePalette.Hull600, EclipsePalette.PhosphorBase, EclipsePalette.PhosphorBase),
                     hover: new(EclipsePalette.Hull500, EclipsePalette.PhosphorHot, EclipsePalette.PhosphorGlow),
                     pressed: new(EclipsePalette.PhosphorHot, EclipsePalette.PhosphorHot, EclipsePalette.Hull950),
                     disabled: new(EclipsePalette.Hull800, EclipsePalette.PhosphorTrace, EclipsePalette.PhosphorTrace)))
            yield return rule;

        // Primary: always solid.
        foreach (var rule in Variant(ClassPrimary,
                     normal: new(EclipsePalette.PhosphorBase, EclipsePalette.PhosphorBase, EclipsePalette.Hull950),
                     hover: new(EclipsePalette.PhosphorHot, EclipsePalette.PhosphorGlow, EclipsePalette.Hull950),
                     pressed: new(EclipsePalette.PhosphorDim, EclipsePalette.PhosphorDim, EclipsePalette.Hull950),
                     disabled: new(EclipsePalette.PhosphorWash, EclipsePalette.PhosphorTrace, EclipsePalette.PhosphorTrace)))
            yield return rule;

        // Safe toggle: green outline + text when on.
        foreach (var rule in Variant(ClassSafe,
                     normal: new(EclipsePalette.Hull600, EclipsePalette.PhosphorTrace, EclipsePalette.PhosphorDim),
                     hover: new(EclipsePalette.Hull500, EclipsePalette.SafeInk, EclipsePalette.SafeOnDark),
                     pressed: new(EclipsePalette.SafeDisabled, EclipsePalette.SafeInk, EclipsePalette.SafeOnDark),
                     disabled: new(EclipsePalette.Hull800, EclipsePalette.PhosphorTrace, EclipsePalette.PhosphorTrace)))
            yield return rule;

        // Destructive.
        foreach (var cls in new[] { StyleBase.ButtonCaution, StyleNano.StyleClassButtonColorRed })
        {
            foreach (var rule in Variant(cls,
                         normal: new(EclipsePalette.Hull600, EclipsePalette.DangerInk, EclipsePalette.DangerOnDark),
                         hover: new(EclipsePalette.DangerFill, EclipsePalette.DangerOnDark, EclipsePalette.Aluminium50),
                         pressed: new(EclipsePalette.DangerInk, EclipsePalette.DangerInk, EclipsePalette.Aluminium50),
                         disabled: new(EclipsePalette.DangerDisabled, EclipsePalette.DangerDisabled, EclipsePalette.DangerFill)))
                yield return rule;
        }

        // Cards (character slots): selected = Phosphor outline on a Phosphor wash, not a solid fill,
        // so the sprite and text stay readable.
        foreach (var rule in Variant(ClassCard,
                     normal: new(EclipsePalette.Hull700, EclipsePalette.Hull500, EclipsePalette.Aluminium50),
                     hover: new(EclipsePalette.Hull600, EclipsePalette.PhosphorDim, EclipsePalette.Aluminium50),
                     pressed: new(EclipsePalette.PhosphorWash, EclipsePalette.PhosphorBase, EclipsePalette.Aluminium50),
                     disabled: new(EclipsePalette.Hull800, EclipsePalette.Hull600, EclipsePalette.Aluminium600),
                     margin: 6))
            yield return rule;

        yield return LabelRule(ClassCardTitle, EclipsePalette.PhosphorHot);
        yield return LabelRule(ClassCardSubtitle, EclipsePalette.PhosphorDim);
        yield return LabelRule(ClassCardValue, EclipsePalette.SafeOnDark);

        // Option buttons keep their own label; colour it like a default button's.
        yield return new StyleRule(
            new SelectorChild(
                new SelectorElement(typeof(OptionButton), null, null, null),
                new SelectorElement(typeof(Label), new[] { OptionButton.StyleClassOptionButton }, null, null)),
            new[] { new StyleProperty(Label.StylePropertyFontColor, EclipsePalette.PhosphorBase) });

        // Lists (hair, markings, ...): dark well with a Trace outline; selected row in a Phosphor wash with a
        // Phosphor edge. ItemList draws every row's text in one colour, so the selection can't be a solid fill.
        yield return new StyleRule(
            new SelectorElement(typeof(ItemList), null, null, null),
            new[]
            {
                new StyleProperty(ItemList.StylePropertyBackground, new StyleBoxFlat
                {
                    BackgroundColor = EclipsePalette.Hull900,
                    BorderColor = EclipsePalette.PhosphorTrace,
                    BorderThickness = new Thickness(1),
                }),
                new StyleProperty(ItemList.StylePropertyItemBackground, ListRow(EclipsePalette.Hull800, null)),
                new StyleProperty(ItemList.StylePropertyDisabledItemBackground, ListRow(EclipsePalette.Hull950, null)),
                new StyleProperty(ItemList.StylePropertySelectedItemBackground, ListRow(EclipsePalette.PhosphorTrace, EclipsePalette.PhosphorHot)),
                new StyleProperty(Label.StylePropertyFontColor, EclipsePalette.Aluminium100),
            });

        // Text fields (search boxes, name, age, hex): flat Hull well, Phosphor text, dim placeholder.
        var field = new StyleBoxFlat
        {
            BackgroundColor = EclipsePalette.Hull950,
            BorderColor = EclipsePalette.PhosphorTrace,
            BorderThickness = new Thickness(1),
        };
        field.SetContentMarginOverride(StyleBox.Margin.Horizontal, 6);
        field.SetContentMarginOverride(StyleBox.Margin.Vertical, 2);

        yield return new StyleRule(
            new SelectorElement(typeof(LineEdit), null, null, null),
            new[]
            {
                new StyleProperty(LineEdit.StylePropertyStyleBox, field),
                new StyleProperty(Label.StylePropertyFontColor, EclipsePalette.PhosphorGlow),
                new StyleProperty(LineEdit.StylePropertyCursorColor, EclipsePalette.PhosphorHot),
                new StyleProperty(LineEdit.StylePropertySelectionColor, EclipsePalette.PhosphorTrace),
            });
        yield return new StyleRule(
            new SelectorElement(typeof(LineEdit), null, null, new[] { LineEdit.StylePseudoClassPlaceholder }),
            new[] { new StyleProperty(Label.StylePropertyFontColor, EclipsePalette.PhosphorDim) });

        // Colour pickers: the engine packs the HSV/RGB dropdown and the colour name together with no gap.
        // Header label = Label > BoxContainer (header) > BoxContainer (root) > ColorSelectorSliders.
        var pickerRoot = new SelectorChild(
            new SelectorElement(typeof(ColorSelectorSliders), null, null, null),
            new SelectorElement(typeof(BoxContainer), null, null, null));
        var pickerRow = new SelectorChild(pickerRoot, new SelectorElement(typeof(BoxContainer), null, null, null));
        yield return new StyleRule(
            new SelectorChild(pickerRow, new SelectorElement(typeof(Label), null, null, null)),
            new[]
            {
                new StyleProperty(nameof(Control.Margin), new Thickness(8, 0, 0, 0)),
                new StyleProperty(Label.StylePropertyFontColor, EclipsePalette.PhosphorDim),
            });
    }

    // Window chrome and the chat box: flat Hull panels with thin Phosphor/Rust lines instead of Nano's angled textures.
    private static IEnumerable<StyleRule> ChromeRules()
    {
        StyleRule Panel(string cls, StyleBox box) => new(
            new SelectorElement(typeof(PanelContainer), new[] { cls }, null, null),
            new[]
            {
                new StyleProperty(PanelContainer.StylePropertyPanel, box),
                new StyleProperty(Control.StylePropertyModulateSelf, Color.White),
            });

        // AngleRect: window backgrounds and grouped sections (e.g. loadout groups).
        var angle = new StyleBoxFlat
        {
            BackgroundColor = EclipsePalette.Hull900,
            BorderColor = EclipsePalette.PhosphorTrace,
            BorderThickness = new Thickness(1),
        };
        angle.SetContentMarginOverride(StyleBox.Margin.All, 6);
        yield return Panel("AngleRect", angle);
        yield return Panel("BackgroundOpenRight", new StyleBoxFlat { BackgroundColor = EclipsePalette.Hull800 });
        yield return Panel("BackgroundOpenLeft", new StyleBoxFlat { BackgroundColor = EclipsePalette.Hull800 });

        // FancyWindow header.
        yield return Panel("WindowHeadingBackground", new StyleBoxFlat { BackgroundColor = EclipsePalette.Hull800 });
        yield return Panel("LowDivider", new StyleBoxFlat
        {
            BackgroundColor = EclipsePalette.RustDim,
            ContentMarginLeftOverride = 2,
            ContentMarginBottomOverride = 2,
        });
        yield return new StyleRule(
            new SelectorElement(typeof(Label), new[] { "FancyWindowTitle" }, null, null),
            new[] { new StyleProperty(Label.StylePropertyFontColor, EclipsePalette.PhosphorHot) });

        // Chat: dark well with a Trace outline; the input row gets a Trace rule above it.
        yield return Panel(StyleNano.StyleClassChatPanel, ChatPanelBox(1f));
        var sub = new StyleBoxFlat
        {
            BackgroundColor = EclipsePalette.Hull900,
            BorderColor = EclipsePalette.PhosphorTrace,
            BorderThickness = new Thickness(0, 1, 0, 0),
        };
        sub.SetContentMarginOverride(StyleBox.Margin.All, 2);
        yield return Panel(StyleNano.StyleClassChatSubPanel, sub);
    }

    /// <summary>The chat window's panel at the given background opacity (the chat opacity setting).</summary>
    public static StyleBoxFlat ChatPanelBox(float opacity)
    {
        return new StyleBoxFlat
        {
            BackgroundColor = EclipsePalette.Hull950.WithAlpha(opacity),
            BorderColor = EclipsePalette.PhosphorTrace.WithAlpha(MathF.Max(opacity, 0.6f)),
            BorderThickness = new Thickness(1),
        };
    }

    private static StyleBoxFlat ListRow(Color background, Color? edge)
    {
        var box = new StyleBoxFlat { BackgroundColor = background };
        if (edge is { } e)
        {
            box.BorderColor = e;
            box.BorderThickness = new Thickness(2, 0, 0, 0);
        }

        box.SetContentMarginOverride(StyleBox.Margin.Vertical, 2);
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, 4);
        return box;
    }

    private static IEnumerable<StyleRule> Variant(string? styleClass, Look normal, Look hover, Look pressed, Look disabled, float margin = 2)
    {
        var looks = new[] { normal, hover, pressed, disabled };
        var classes = styleClass == null
            ? new[] { ContainerButton.StyleClassButton }
            : new[] { ContainerButton.StyleClassButton, styleClass };

        for (var i = 0; i < States.Length; i++)
        {
            var look = looks[i];
            var box = new StyleBoxFlat
            {
                BackgroundColor = look.Background,
                BorderColor = look.Border,
                BorderThickness = new Thickness(1),
            };
            box.SetContentMarginOverride(StyleBox.Margin.Horizontal, 8);
            box.SetContentMarginOverride(StyleBox.Margin.Vertical, margin);

            var pseudo = new[] { States[i] };

            yield return new StyleRule(
                new SelectorElement(typeof(ContainerButton), classes, null, pseudo),
                new[]
                {
                    new StyleProperty(ContainerButton.StylePropertyStyleBox, box),
                    new StyleProperty(Control.StylePropertyModulateSelf, Color.White),
                });

            // A Button restyles its own label whenever its state changes, so this follows hover/press.
            yield return new StyleRule(
                new SelectorChild(
                    new SelectorElement(typeof(Button), classes, null, pseudo),
                    new SelectorElement(typeof(Label), null, null, null)),
                new[] { new StyleProperty(Label.StylePropertyFontColor, look.Text) });
        }
    }

    private static StyleRule LabelRule(string styleClass, Color color)
    {
        return new StyleRule(
            new SelectorElement(typeof(Label), new[] { styleClass }, null, null),
            new[] { new StyleProperty(Label.StylePropertyFontColor, color) });
    }
}

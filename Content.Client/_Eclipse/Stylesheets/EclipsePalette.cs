namespace Content.Client._Eclipse.Stylesheets;

/// <summary>
/// Eclipse Sector colour palette. Use these instead of hard-coded hex values so the UI stays consistent.
/// </summary>
/// <remarks>
/// <para><b>Using it in XAML</b></para>
/// <para>1. Declare the namespace on the root element of your .xaml file:</para>
/// <code>
/// xmlns:eclipse="clr-namespace:Content.Client._Eclipse.Stylesheets"
/// </code>
/// <para>2. Reference a colour with <c>{x:Static}</c> wherever a <c>Color</c> is expected:</para>
/// <code>
/// &lt;Label Text="Hello" FontColorOverride="{x:Static eclipse:EclipsePalette.PhosphorBase}" /&gt;
///
/// &lt;PanelContainer&gt;
///     &lt;PanelContainer.PanelOverride&gt;
///         &lt;gfx:StyleBoxFlat BackgroundColor="{x:Static eclipse:EclipsePalette.Hull800}"
///                           BorderColor="{x:Static eclipse:EclipsePalette.PhosphorTrace}"
///                           BorderThickness="3" /&gt;
///     &lt;/PanelContainer.PanelOverride&gt;
/// &lt;/PanelContainer&gt;
///
/// &lt;controls:HLine Color="{x:Static eclipse:EclipsePalette.RustDim}" Thickness="2" /&gt;
/// </code>
/// <para>(<c>gfx</c> is <c>xmlns:gfx="clr-namespace:Robust.Client.Graphics;assembly=Robust.Client"</c>.)</para>
///
/// <para><b>Using it in C#</b></para>
/// <code>
/// label.FontColorOverride = EclipsePalette.DangerOnDark;
/// var faded = EclipsePalette.Hull950.WithAlpha(0.8f);
/// </code>
///
/// <para><b>Notes</b></para>
/// <list type="bullet">
/// <item>Members must stay <c>public static readonly</c> fields; <c>{x:Static}</c> can't see instance members.</item>
/// <item>For transparency in XAML there's no inline <c>WithAlpha</c>: add a new field here instead.</item>
/// <item>Number suffixes follow the palette sheet: lower = lighter for Aluminium, higher = darker for Hull.</item>
/// <item>Department accents follow Phosphor's stops: Cryo for medical screens, Ion for science screens.</item>
/// <item>Phosphor, Cryo, Ion, Rust, Danger, Safe and Info go from light to dark: Glow/OnDark, Hot/Bright, Base/Ink, Dim/Fill, Trace/Disabled, Wash.</item>
/// <item>Text on a dark panel: PhosphorBase (labels) or Aluminium50 (values). Text on a PhosphorHot fill: Hull950.</item>
/// </list>
/// </remarks>
public static class EclipsePalette
{
    // Aluminium: window frames, bezels and outer borders.
    public static readonly Color Aluminium50 = Color.FromHex("#F2F4F5");
    public static readonly Color Aluminium100 = Color.FromHex("#E3E7EA");
    public static readonly Color Aluminium200 = Color.FromHex("#C8CED3");
    public static readonly Color Aluminium400 = Color.FromHex("#9AA3AA");
    public static readonly Color Aluminium600 = Color.FromHex("#5F6870");

    // Hull: panel, window and field backgrounds (warm, near-black browns).
    public static readonly Color Hull500 = Color.FromHex("#383022");
    public static readonly Color Hull600 = Color.FromHex("#282217");
    public static readonly Color Hull700 = Color.FromHex("#1D1910");
    public static readonly Color Hull800 = Color.FromHex("#15120C");
    public static readonly Color Hull900 = Color.FromHex("#0E0C08");
    public static readonly Color Hull950 = Color.FromHex("#080705");

    // Phosphor: UI text, active lines and selected state (the brand amber).
    public static readonly Color PhosphorGlow = Color.FromHex("#FFE7A1");
    public static readonly Color PhosphorHot = Color.FromHex("#FFC93C");
    public static readonly Color PhosphorBase = Color.FromHex("#F0B323");
    public static readonly Color PhosphorDim = Color.FromHex("#A9780F");
    public static readonly Color PhosphorTrace = Color.FromHex("#5A3F0B");
    public static readonly Color PhosphorWash = Color.FromHex("#221906");

    // Cryo: medical accent. Selected state and readouts on medical screens, used beside Phosphor.
    public static readonly Color CryoGlow = Color.FromHex("#D6F1FF");
    public static readonly Color CryoHot = Color.FromHex("#8FD3FF");
    public static readonly Color CryoBase = Color.FromHex("#4FA8E0");
    public static readonly Color CryoDim = Color.FromHex("#3A86B8");
    public static readonly Color CryoTrace = Color.FromHex("#173A52");
    public static readonly Color CryoWash = Color.FromHex("#0A1A24");

    // Ion: science accent. Selected state and readouts on science screens, used beside Phosphor.
    public static readonly Color IonGlow = Color.FromHex("#E8DEFF");
    public static readonly Color IonHot = Color.FromHex("#B9A6FF");
    public static readonly Color IonBase = Color.FromHex("#8E74F2");
    public static readonly Color IonDim = Color.FromHex("#7A62D6");
    public static readonly Color IonTrace = Color.FromHex("#2E2357");
    public static readonly Color IonWash = Color.FromHex("#130F26");

    // Rust: dividers, grid lines and accents.
    public static readonly Color RustBright = Color.FromHex("#E5774A");
    public static readonly Color RustBase = Color.FromHex("#B95A2E");
    public static readonly Color RustDim = Color.FromHex("#7A381A");
    public static readonly Color RustTrace = Color.FromHex("#3A1A0D");

    // Danger: errors, warnings and destructive actions.
    public static readonly Color DangerOnDark = Color.FromHex("#FF5B3D");
    public static readonly Color DangerInk = Color.FromHex("#D63A22");
    public static readonly Color DangerFill = Color.FromHex("#8F2616");
    public static readonly Color DangerDisabled = Color.FromHex("#36130B");

    // Safe: confirm, valid input and lock-on.
    public static readonly Color SafeOnDark = Color.FromHex("#7CF29A");
    public static readonly Color SafeInk = Color.FromHex("#3FCB6B");
    public static readonly Color SafeFill = Color.FromHex("#1F7A3F");
    public static readonly Color SafeDisabled = Color.FromHex("#10301C");

    // Info: IDs, coordinates and tooltips.
    public static readonly Color InfoOnDark = Color.FromHex("#7FE6D8");
    public static readonly Color InfoInk = Color.FromHex("#3DBDAC");
    public static readonly Color InfoFill = Color.FromHex("#1C6A61");
    public static readonly Color InfoDisabled = Color.FromHex("#0D2D2A");
}

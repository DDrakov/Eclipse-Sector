using Content.Client.UserInterface.Controls;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Eclipse.UserInterface;

/// <summary>
/// Eclipse: makes a radar fill its box and resize with the window.
/// </summary>
/// <remarks>Set <c>InheritChildMeasure="False"</c> on the box.</remarks>
public static class EclipseRadarFit
{
    public static void Attach(LayoutContainer box, MapGridControl radar)
    {
        radar.HorizontalAlignment = Control.HAlignment.Center;
        radar.VerticalAlignment = Control.VAlignment.Center;
        LayoutContainer.SetAnchorPreset(radar, LayoutContainer.LayoutPreset.Wide);

        box.OnResized += () => Fit(box, radar);
        Fit(box, radar);
    }

    private static void Fit(LayoutContainer box, MapGridControl radar)
    {
        var size = MathF.Min(box.Width, box.Height);
        if (size <= 0)
            return;

        radar.SetFitSize(size);
    }
}

using Content.Client._Eclipse.Stylesheets; // Eclipse
using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;

namespace Content.Client.UserInterface.Controls;

public sealed partial class MenuButton : ContainerButton
{
    [Dependency] private IInputManager _inputManager = default!;
    public const string StyleClassLabelTopButton = "topButtonLabel";
    public const string StyleClassRedTopButton = "topButtonLabel";

    private static readonly Color ColorNormal = Color.FromHex("#8f8f8f");
    private static readonly Color ColorRedNormal = Color.FromHex("#FEFEFE");
    private static readonly Color ColorHovered = Color.FromHex("#363636");
    private static readonly Color ColorRedHovered = Color.FromHex("#FFFFFF");
    private static readonly Color ColorPressed = Color.FromHex("#878787");

    private const float VertPad = 8f;
    private Color NormalColor => HasStyleClass(StyleClassRedTopButton) ? ColorRedNormal : ColorNormal;
    private Color HoveredColor => HasStyleClass(StyleClassRedTopButton) ? ColorRedHovered : ColorHovered;

    private BoundKeyFunction _function;
    private readonly BoxContainer _root;
    private readonly TextureRect? _buttonIcon;
    private readonly Label? _buttonLabel;

    public string AppendStyleClass { set => AddStyleClass(value); }
    public Texture? Icon { get => _buttonIcon!.Texture; set => _buttonIcon!.Texture = value; }

    public BoundKeyFunction BoundKey
    {
        get => _function;
        set
        {
            _function = value;
            _buttonLabel!.Text = BoundKeyHelper.ShortKeyName(value);
        }
    }

    public BoxContainer ButtonRoot => _root;

    public MenuButton()
    {
        IoCManager.InjectDependencies(this);
        _buttonIcon = new TextureRect()
        {
            TextureScale = new Vector2(0.5f, 0.5f),
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            VerticalExpand = true,
            Margin = new Thickness(0, VertPad),
            ModulateSelfOverride = NormalColor,
            Stretch = TextureRect.StretchMode.KeepCentered
        };
        _buttonLabel = new Label
        {
            Text = "",
            HorizontalAlignment = HAlignment.Center,
            ModulateSelfOverride = NormalColor,
            StyleClasses = {StyleClassLabelTopButton}
        };
        _root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Children =
            {
                _buttonIcon,
                _buttonLabel
            }
        };
        AddChild(_root);
        ToggleMode = true;
        UpdateChildColors(); // Eclipse: apply the box before the first style pass
    }

    protected override void EnteredTree()
    {
        _inputManager.OnKeyBindingAdded += OnKeyBindingChanged;
        _inputManager.OnKeyBindingRemoved += OnKeyBindingChanged;
        _inputManager.OnInputModeChanged += OnKeyBindingChanged;
    }

    protected override void ExitedTree()
    {
        _inputManager.OnKeyBindingAdded -= OnKeyBindingChanged;
        _inputManager.OnKeyBindingRemoved -= OnKeyBindingChanged;
        _inputManager.OnInputModeChanged -= OnKeyBindingChanged;
    }


    private void OnKeyBindingChanged(IKeyBinding obj)
    {
        _buttonLabel!.Text = BoundKeyHelper.ShortKeyName(_function);
    }

    private void OnKeyBindingChanged()
    {
        _buttonLabel!.Text = BoundKeyHelper.ShortKeyName(_function);
    }

    protected override void StylePropertiesChanged()
    {
        // colors of children depend on style, so ensure we update when style is changed
        base.StylePropertiesChanged();
        UpdateChildColors();
    }

    // Eclipse: retro console look. Same icons and key labels; flat Hull block with a Phosphor outline,
    // solid Phosphor while its window is open. Replaces the Nano grey texture and its tints.
    private static StyleBoxFlat EclipseBox(Color background, Color border)
    {
        var box = new StyleBoxFlat
        {
            BackgroundColor = background,
            BorderColor = border,
            BorderThickness = new Thickness(1),
        };
        box.SetContentMarginOverride(StyleBox.Margin.All, 0);
        return box;
    }

    private static readonly StyleBoxFlat EclipseNormal = EclipseBox(EclipsePalette.Hull700, EclipsePalette.PhosphorDim);
    private static readonly StyleBoxFlat EclipseHover = EclipseBox(EclipsePalette.Hull500, EclipsePalette.PhosphorHot);
    private static readonly StyleBoxFlat EclipsePressed = EclipseBox(EclipsePalette.PhosphorHot, EclipsePalette.PhosphorHot);
    private static readonly StyleBoxFlat EclipseDisabled = EclipseBox(EclipsePalette.Hull800, EclipsePalette.PhosphorTrace);

    private void UpdateChildColors()
    {
        if (_buttonIcon == null || _buttonLabel == null) return;

        // The stylesheet tints the whole button (modulate-self); keep it neutral so the box colours are exact.
        ModulateSelfOverride = Color.White;

        Color content;
        switch (DrawMode)
        {
            case DrawModeEnum.Pressed:
                StyleBoxOverride = EclipsePressed;
                content = EclipsePalette.Hull950;
                break;

            case DrawModeEnum.Hover:
                StyleBoxOverride = EclipseHover;
                content = EclipsePalette.PhosphorGlow;
                break;

            case DrawModeEnum.Disabled:
                StyleBoxOverride = EclipseDisabled;
                content = EclipsePalette.PhosphorTrace;
                break;

            default:
                StyleBoxOverride = EclipseNormal;
                content = EclipsePalette.PhosphorBase;
                break;
        }

        _buttonIcon.ModulateSelfOverride = content;
        _buttonLabel.ModulateSelfOverride = content;
    }
    // End Eclipse


    protected override void DrawModeChanged()
    {
        base.DrawModeChanged();
        UpdateChildColors();
    }
}

using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Windows.Input;
using Artemis.Core;
using Artemis.UI.Shared.Providers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ReactiveUI;
using SkiaSharp;

namespace Artemis.UI.Shared.Controls.GradientPicker;

/// <summary>
///     Represents a gradient picker that can be used to edit a gradient.
/// </summary>
public class GradientPicker : TemplatedControl
{
    /// <summary>
    ///     Gets or sets the color gradient.
    /// </summary>
    public static readonly StyledProperty<ColorGradient> ColorGradientProperty =
        AvaloniaProperty.Register<GradientPicker, ColorGradient>(nameof(ColorGradient), defaultValue: ColorGradient.GetUnicornBarf());

    /// <summary>
    ///     Gets or sets the currently selected color stop.
    /// </summary>
    public static readonly StyledProperty<ColorGradientStop?> SelectedColorStopProperty =
        AvaloniaProperty.Register<GradientPicker, ColorGradientStop?>(nameof(SelectedColorStop), defaultBindingMode: BindingMode.TwoWay);

    /// <summary>
    ///     Gets or sets a boolean indicating whether the gradient picker should be in compact mode or not.
    /// </summary>
    public static readonly StyledProperty<bool> IsCompactProperty =
        AvaloniaProperty.Register<GradientPicker, bool>(nameof(IsCompact), defaultBindingMode: BindingMode.TwoWay);

    /// <summary>
    ///     Gets or sets a storage provider to use for storing and loading gradients.
    /// </summary>
    public static readonly StyledProperty<IColorGradientStorageProvider?> StorageProviderProperty =
        AvaloniaProperty.Register<GradientPicker, IColorGradientStorageProvider?>(nameof(StorageProvider));

    /// <summary>
    ///     Gets or sets the color of the selected stop as HSV.
    /// </summary>
    public static readonly StyledProperty<HsvColor> SelectedHsvColorProperty =
        AvaloniaProperty.Register<GradientPicker, HsvColor>(nameof(SelectedHsvColor), defaultBindingMode: BindingMode.TwoWay);

    /// <summary>
    ///     Gets the linear gradient brush representing the color gradient.
    /// </summary>
    public static readonly DirectProperty<GradientPicker, LinearGradientBrush> LinearGradientBrushProperty =
        AvaloniaProperty.RegisterDirect<GradientPicker, LinearGradientBrush>(nameof(LinearGradientBrush), g => g.LinearGradientBrush);

    /// <summary>
    ///     Gets the command to execute when deleting stops.
    /// </summary>
    public static readonly DirectProperty<GradientPicker, ICommand> DeleteStopProperty =
        AvaloniaProperty.RegisterDirect<GradientPicker, ICommand>(nameof(DeleteStop), g => g.DeleteStop);

    /// <summary>
    /// Gets the color gradient currently being edited, for internal use only
    /// </summary>
    public static readonly DirectProperty<GradientPicker, ColorGradient> EditingColorGradientProperty =
        AvaloniaProperty.RegisterDirect<GradientPicker, ColorGradient>(nameof(EditingColorGradient), g => g.EditingColorGradient);

    private readonly ICommand _deleteStop;
    private Button? _addStop;
    private Button? _flipStops;
    private ItemsControl? _gradientStops;
    private Button? _randomize;
    private Button? _rotateStops;
    private bool _shiftDown;
    private Button? _spreadStops;
    private Control? _stopGhost;
    private Border? _stopTrack;
    private bool _syncingHsvColor;
    private Button? _toggleSeamless;
    private ColorGradient _colorGradient = null!;

    /// <summary>
    ///     Creates a new instance of the <see cref="GradientPicker" /> class.
    /// </summary>
    public GradientPicker()
    {
        EditingColorGradient = ColorGradient.GetUnicornBarf();
        _deleteStop = ReactiveCommand.Create<ColorGradientStop>(s =>
        {
            if (ColorGradient.Count <= 2)
                return;

            int index = EditingColorGradient.IndexOf(s);
            EditingColorGradient.Remove(s);
            if (index > EditingColorGradient.Count - 1)
                index--;

            SelectedColorStop = EditingColorGradient.ElementAtOrDefault(index);
        });
        
        PropertyChanged += OnPropertyChanged;
    }

    /// <summary>
    ///     Gets or sets the color gradient.
    /// </summary>
    public ColorGradient ColorGradient
    {
        get => GetValue(ColorGradientProperty);
        set => SetValue(ColorGradientProperty, value);
    }

    /// <summary>
    ///     Gets or sets the currently selected color stop.
    /// </summary>
    public ColorGradientStop? SelectedColorStop
    {
        get => GetValue(SelectedColorStopProperty);
        set => SetValue(SelectedColorStopProperty, value);
    }

    /// <summary>
    ///     Gets or sets a boolean indicating whether the gradient picker should be in compact mode or not.
    /// </summary>
    public bool IsCompact
    {
        get => GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    /// <summary>
    ///     Gets or sets a storage provider to use for storing and loading gradients.
    /// </summary>
    public IColorGradientStorageProvider? StorageProvider
    {
        get => GetValue(StorageProviderProperty);
        set => SetValue(StorageProviderProperty, value);
    }

    /// <summary>
    ///     Gets or sets the color of the selected stop as HSV.
    /// </summary>
    public HsvColor SelectedHsvColor
    {
        get => GetValue(SelectedHsvColorProperty);
        set => SetValue(SelectedHsvColorProperty, value);
    }

    /// <summary>
    ///     Gets the linear gradient brush representing the color gradient.
    /// </summary>
    public LinearGradientBrush LinearGradientBrush { get; } = new();

    /// <summary>
    ///     Gets the command to execute when deleting stops.
    /// </summary>
    public ICommand DeleteStop
    {
        get => _deleteStop;
        private init => SetAndRaise(DeleteStopProperty, ref _deleteStop, value);
    }
    
    /// <summary>
    /// Gets the color gradient backing the editor, this is a copy of <see cref="ColorGradient"/>.
    /// </summary>
    public ColorGradient EditingColorGradient
    {
        get => _colorGradient;
        private set => SetAndRaise(EditingColorGradientProperty, ref _colorGradient, value);
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (_stopTrack != null)
        {
            _stopTrack.PointerPressed -= StopTrackOnPointerPressed;
            _stopTrack.PointerMoved -= StopTrackOnPointerMoved;
            _stopTrack.PointerExited -= StopTrackOnPointerExited;
        }
        if (_addStop != null)
            _addStop.Click -= AddStopOnClick;
        if (_spreadStops != null)
            _spreadStops.Click -= SpreadStopsOnClick;
        if (_toggleSeamless != null)
            _toggleSeamless.Click -= ToggleSeamlessOnClick;
        if (_flipStops != null)
            _flipStops.Click -= FlipStopsOnClick;
        if (_rotateStops != null)
            _rotateStops.Click -= RotateStopsOnClick;
        if (_randomize != null)
            _randomize.Click -= RandomizeOnClick;

        _stopTrack = e.NameScope.Find<Border>("StopTrack");
        _stopGhost = e.NameScope.Find<Control>("StopGhost");
        _gradientStops = e.NameScope.Find<ItemsControl>("GradientStops");
        _addStop = e.NameScope.Find<Button>("AddStop");
        _spreadStops = e.NameScope.Find<Button>("SpreadStops");
        _toggleSeamless = e.NameScope.Find<Button>("ToggleSeamless");
        _flipStops = e.NameScope.Find<Button>("FlipStops");
        _rotateStops = e.NameScope.Find<Button>("RotateStops");
        _randomize = e.NameScope.Find<Button>("Randomize");
        
        if (_stopTrack != null)
        {
            _stopTrack.PointerPressed += StopTrackOnPointerPressed;
            _stopTrack.PointerMoved += StopTrackOnPointerMoved;
            _stopTrack.PointerExited += StopTrackOnPointerExited;
        }
        if (_addStop != null)
            _addStop.Click += AddStopOnClick;
        if (_spreadStops != null)
            _spreadStops.Click += SpreadStopsOnClick;
        if (_toggleSeamless != null)
            _toggleSeamless.Click += ToggleSeamlessOnClick;
        if (_flipStops != null)
            _flipStops.Click += FlipStopsOnClick;
        if (_rotateStops != null)
            _rotateStops.Click += RotateStopsOnClick;
        if (_randomize != null)
            _randomize.Click += RandomizeOnClick;

        base.OnApplyTemplate(e);
    }


    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ApplyToField();

        KeyUp += OnKeyUp;
        KeyDown += OnKeyDown;
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ApplyToProperty();
        KeyUp -= OnKeyUp;
        KeyDown -= OnKeyDown;

        _shiftDown = false;
    }

    private void ApplyToField()
    {
        EditingColorGradient = new ColorGradient(ColorGradient);
        EditingColorGradient.CollectionChanged += ColorGradientOnCollectionChanged;
        EditingColorGradient.StopChanged += ColorGradientOnStopChanged;
        SelectedColorStop = EditingColorGradient.FirstOrDefault();
        UpdateGradient();
    }

    private void ApplyToProperty()
    {
        // Remove extra color gradients
        while (ColorGradient.Count > EditingColorGradient.Count)
            ColorGradient.RemoveAt(ColorGradient.Count - 1);

        for (int index = 0; index < EditingColorGradient.Count; index++)
        {
            ColorGradientStop colorGradientStop = EditingColorGradient[index];
            // Add missing color gradients
            if (index >= ColorGradient.Count)
            {
                ColorGradient.Add(new ColorGradientStop(colorGradientStop.Color, colorGradientStop.Position));
            }
            // Update existing color gradients
            else
            {
                ColorGradient[index].Color = colorGradientStop.Color;
                ColorGradient[index].Position = colorGradientStop.Position;
            }
        }
    }

    private void ColorGradientOnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        UpdateGradient();
        ApplyToProperty();
    }

    private void ColorGradientOnStopChanged(object? sender, EventArgs e)
    {
        UpdateGradient();
        ApplyToProperty();
        UpdateSelectedHsvColor();
    }

    private void OnSelectedColorStopChanged(ColorGradientStop? previous)
    {
        // The stop list drops its selection when re-sorting moves the selected stop, select that stop again
        if (SelectedColorStop == null && previous != null && EditingColorGradient.Any(s => ReferenceEquals(s, previous)))
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (SelectedColorStop == null && EditingColorGradient.Any(s => ReferenceEquals(s, previous)))
                    SelectedColorStop = previous;
            });
            return;
        }

        UpdateSelectedHsvColor();
    }

    private void UpdateSelectedHsvColor()
    {
        if (SelectedColorStop == null || _syncingHsvColor)
            return;

        // Keep the current HSV value when it already gives this color, so hue and saturation survive black, white and gray
        SKColor color = SelectedColorStop.Color;
        Color current = SelectedHsvColor.ToRgb();
        if (current.A == color.Alpha && current.R == color.Red && current.G == color.Green && current.B == color.Blue)
            return;

        _syncingHsvColor = true;
        SelectedHsvColor = Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue).ToHsv();
        _syncingHsvColor = false;
    }

    private void ApplySelectedHsvColor()
    {
        if (SelectedColorStop == null || _syncingHsvColor)
            return;

        Color color = SelectedHsvColor.ToRgb();
        _syncingHsvColor = true;
        SelectedColorStop.Color = new SKColor(color.R, color.G, color.B, color.A);
        _syncingHsvColor = false;
    }

    private void UpdateGradient()
    {
        // Update the display gradient
        GradientStops collection = [];
        foreach (ColorGradientStop c in EditingColorGradient.OrderBy(s => s.Position))
            collection.Add(new GradientStop(Color.FromArgb(c.Color.Alpha, c.Color.Red, c.Color.Green, c.Color.Blue), c.Position));

        LinearGradientBrush.GradientStops = collection;
    }

    private float? GetTrackPosition(PointerEventArgs e)
    {
        if (_gradientStops == null || _gradientStops.Bounds.Width <= 0)
            return null;

        double position = e.GetPosition(_gradientStops).X / _gradientStops.Bounds.Width;
        return MathF.Round((float) Math.Clamp(position, 0, 1), 3, MidpointRounding.AwayFromZero);
    }

    private void AddStopAt(float position)
    {
        ColorGradientStop newStop = new(EditingColorGradient.GetColor(position), position);
        EditingColorGradient.Add(newStop);
        SelectedColorStop = newStop;
    }

    private void StopTrackOnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || GetTrackPosition(e) is not { } position)
            return;

        AddStopAt(position);
        if (_stopGhost != null)
            _stopGhost.IsVisible = false;
        e.Handled = true;
    }

    private void StopTrackOnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_stopGhost == null || _gradientStops == null || GetTrackPosition(e) is not { } position)
            return;

        Canvas.SetLeft(_stopGhost, position * _gradientStops.Bounds.Width);
        _stopGhost.IsVisible = true;
    }

    private void StopTrackOnPointerExited(object? sender, PointerEventArgs e)
    {
        if (_stopGhost != null)
            _stopGhost.IsVisible = false;
    }

    private void AddStopOnClick(object? sender, RoutedEventArgs e)
    {
        // The space before the first stop and after the last one count as gaps too
        List<float> bounds = [0f, ..EditingColorGradient.Select(s => s.Position).Order(), 1f];
        float position = 0.5f;
        float largestGap = 0;
        for (int i = 1; i < bounds.Count; i++)
        {
            float gap = bounds[i] - bounds[i - 1];
            if (gap <= largestGap)
                continue;

            largestGap = gap;
            position = bounds[i - 1] + gap / 2;
        }

        AddStopAt(MathF.Round(position, 3, MidpointRounding.AwayFromZero));
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.LeftShift or Key.RightShift)
            _shiftDown = true;
    }

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.LeftShift or Key.RightShift)
            _shiftDown = false;

        // Delete while typing in the hex or position box edits the text, not the gradient
        if (e.Source is Visual source && source.FindAncestorOfType<TextBox>(true) != null)
            return;

        if (e.Key != Key.Delete || SelectedColorStop == null || EditingColorGradient.Count <= 2)
            return;
        
        DeleteStop.Execute(SelectedColorStop);
        e.Handled = true;
    }

    private void SpreadStopsOnClick(object? sender, RoutedEventArgs e)
    {
        EditingColorGradient.SpreadStops();
    }

    private void ToggleSeamlessOnClick(object? sender, RoutedEventArgs e)
    {
        if (EditingColorGradient.Count < 2)
            return;

        EditingColorGradient.ToggleSeamless();

        // Turning seamless off removes the last stop, which may have been the selected one
        if (SelectedColorStop == null || !EditingColorGradient.Any(s => ReferenceEquals(s, SelectedColorStop)))
            SelectedColorStop = EditingColorGradient.LastOrDefault();
    }

    private void FlipStopsOnClick(object? sender, RoutedEventArgs e)
    {
        if (EditingColorGradient.Count < 2)
            return;

        EditingColorGradient.FlipStops();
    }

    private void RotateStopsOnClick(object? sender, RoutedEventArgs e)
    {
        if (EditingColorGradient.Count < 2)
            return;

        EditingColorGradient.RotateStops(_shiftDown);
    }

    private void RandomizeOnClick(object? sender, RoutedEventArgs e)
    {
        EditingColorGradient.Randomize(6);
        SelectedColorStop = EditingColorGradient.First();
    }
    
    private void OnPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ColorGradientProperty)
            ApplyToField();
        else if (e.Property == SelectedColorStopProperty)
            OnSelectedColorStopChanged(e.OldValue as ColorGradientStop);
        else if (e.Property == SelectedHsvColorProperty)
            ApplySelectedHsvColor();
    }
}
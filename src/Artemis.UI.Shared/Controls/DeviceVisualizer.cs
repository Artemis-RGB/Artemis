using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Artemis.Core;
using Artemis.UI.Shared.Events;
using Artemis.UI.Shared.Extensions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Artemis.UI.Shared;

/// <summary>
///     Visualizes an <see cref="ArtemisDevice" /> with optional per-LED colors
/// </summary>
public class DeviceVisualizer : Control
{
    // Visualizers load their device image on background threads
    private static readonly Lock BitmapCacheLock = new();
    private static readonly Dictionary<DeviceImageKey, RenderTargetBitmap> BitmapCache = new();

    // One timer for all visualizers, only used on the UI thread
    private static readonly TimeSpan ColorUpdateInterval = TimeSpan.FromSeconds(1.0 / 30);
    private static readonly List<DeviceVisualizer> ColorUpdateTargets = [];
    private static DispatcherTimer? _colorUpdateTimer;

    private readonly List<DeviceVisualizerLed> _deviceVisualizerLeds;
    private readonly Lock _deviceVisualizerLedsLock = new();

    private Rect _deviceBounds;
    private RenderTargetBitmap? _deviceImage;
    private ArtemisDevice? _oldDevice;
    private bool _loading;
    private long _renderedFrames = -1;

    /// <inheritdoc />
    public DeviceVisualizer()
    {
        _deviceVisualizerLeds = [];

        PointerReleased += OnPointerReleased;
        PropertyChanged += OnPropertyChanged;
    }

    /// <inheritdoc />
    public override void Render(DrawingContext drawingContext)
    {
        if (Device == null || _deviceBounds.Width == 0 || _deviceBounds.Height == 0 || _loading)
            return;

        // Determine the scale required to fit the desired size of the control
        double scale = Math.Min(Bounds.Width / _deviceBounds.Width, Bounds.Height / _deviceBounds.Height);

        DrawingContext.PushedState? boundsPush = null;
        try
        {
            // Scale the visualization in the desired bounding box
            if (Bounds.Width > 0 && Bounds.Height > 0)
                boundsPush = drawingContext.PushTransform(Matrix.CreateScale(scale, scale));

            // Apply device rotation
            using DrawingContext.PushedState translationPush = drawingContext.PushTransform(Matrix.CreateTranslation(0 - _deviceBounds.Left, 0 - _deviceBounds.Top));
            using DrawingContext.PushedState rotationPush = drawingContext.PushTransform(Matrix.CreateRotation(Matrix.ToRadians(Device.Rotation)));

            // Render device and LED images 
            if (_deviceImage != null)
                drawingContext.DrawImage(_deviceImage, new Rect(_deviceImage.Size), new Rect(0, 0, Device.RgbDevice.ActualSize.Width, Device.RgbDevice.ActualSize.Height));

            if (!ShowColors)
                return;

            lock (_deviceVisualizerLedsLock)
            {
                // Apply device scale
                using DrawingContext.PushedState scalePush = drawingContext.PushTransform(Matrix.CreateScale(Device.Scale, Device.Scale));
                foreach (DeviceVisualizerLed deviceVisualizerLed in _deviceVisualizerLeds)
                    deviceVisualizerLed.RenderGeometry(drawingContext);
            }
        }
        finally
        {
            boundsPush?.Dispose();
        }
    }

    /// <summary>
    ///     Occurs when a LED of the device has been clicked
    /// </summary>
    public event EventHandler<LedClickedEventArgs>? LedClicked;

    /// <summary>
    ///     Occurs when the device was clicked but not on a LED.
    /// </summary>
    public event EventHandler<PointerReleasedEventArgs>? Clicked;

    /// <summary>
    ///     Invokes the <see cref="LedClicked" /> event
    /// </summary>
    protected virtual void OnLedClicked(LedClickedEventArgs e)
    {
        LedClicked?.Invoke(this, e);
    }

    /// <summary>
    ///     Invokes the <see cref="Clicked" /> event
    /// </summary>
    protected virtual void OnClicked(PointerReleasedEventArgs e)
    {
        Clicked?.Invoke(this, e);
    }

    private static void StartColorUpdates(DeviceVisualizer visualizer)
    {
        ColorUpdateTargets.Add(visualizer);
        if (_colorUpdateTimer == null)
        {
            _colorUpdateTimer = new DispatcherTimer(DispatcherPriority.Background) {Interval = ColorUpdateInterval};
            _colorUpdateTimer.Tick += OnColorUpdateTimerTick;
        }

        if (!_colorUpdateTimer.IsEnabled)
            _colorUpdateTimer.Start();
    }

    private static void StopColorUpdates(DeviceVisualizer visualizer)
    {
        ColorUpdateTargets.Remove(visualizer);
        if (ColorUpdateTargets.Count == 0)
            _colorUpdateTimer?.Stop();
    }

    private static void OnColorUpdateTimerTick(object? sender, EventArgs e)
    {
        foreach (DeviceVisualizer visualizer in ColorUpdateTargets)
            visualizer.UpdateColors();
    }

    private void UpdateColors()
    {
        if (Device == null || !ShowColors || !IsVisible || Opacity <= 0)
            return;

        // Only look at the LEDs if the device got a frame since the last check
        long renderedFrames = Device.RenderedFrames;
        if (renderedFrames == _renderedFrames)
            return;
        _renderedFrames = renderedFrames;

        bool changed = false;
        foreach (DeviceVisualizerLed deviceVisualizerLed in _deviceVisualizerLeds)
            changed |= deviceVisualizerLed.UpdateColor();

        if (changed)
            InvalidateVisual();
    }

    private Rect MeasureDevice()
    {
        if (Device == null || float.IsNaN(Device.RgbDevice.ActualSize.Width) || float.IsNaN(Device.RgbDevice.ActualSize.Height))
            return new Rect();

        Rect deviceRect = new(0, 0, Device.RgbDevice.ActualSize.Width, Device.RgbDevice.ActualSize.Height);
        Geometry geometry = new RectangleGeometry(deviceRect);
        geometry.Transform = new RotateTransform(Device.Rotation);

        return geometry.Bounds;
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (Device == null)
            return;

        Point position = e.GetPosition(this);
        double x = position.X / Bounds.Width;
        double y = position.Y / Bounds.Height;

        Point scaledPosition = new(x * Device.Rectangle.Width, y * Device.Rectangle.Height);
        DeviceVisualizerLed? deviceVisualizerLed = _deviceVisualizerLeds.FirstOrDefault(l => l.HitTest(scaledPosition));
        if (deviceVisualizerLed != null)
            OnLedClicked(new LedClickedEventArgs(deviceVisualizerLed.Led.Device, deviceVisualizerLed.Led, e));
        else
            OnClicked(e);
    }

    private void OnPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == DeviceProperty)
            SetupForDevice();
    }

    private void DeviceUpdated(object? sender, EventArgs e)
    {
        // Raised on whatever thread changed the device, don't block it while the UI thread is busy
        Dispatcher.UIThread.Post(() => _ = SetupForDevice(), DispatcherPriority.Background);
    }

    #region Properties

    /// <summary>
    ///     Gets or sets the <see cref="ArtemisDevice" /> to display
    /// </summary>
    public static readonly StyledProperty<ArtemisDevice?> DeviceProperty =
        AvaloniaProperty.Register<DeviceVisualizer, ArtemisDevice?>(nameof(Device));

    /// <summary>
    ///     Gets or sets the <see cref="ArtemisDevice" /> to display
    /// </summary>
    public ArtemisDevice? Device
    {
        get => GetValue(DeviceProperty);
        set => SetValue(DeviceProperty, value);
    }

    /// <summary>
    ///     Gets or sets boolean indicating  whether or not to show per-LED colors
    /// </summary>
    public static readonly StyledProperty<bool> ShowColorsProperty =
        AvaloniaProperty.Register<DeviceVisualizer, bool>(nameof(ShowColors));

    /// <summary>
    ///     Gets or sets a boolean indicating whether or not to show per-LED colors
    /// </summary>
    public bool ShowColors
    {
        get => GetValue(ShowColorsProperty);
        set => SetValue(ShowColorsProperty, value);
    }

    #endregion

    #region Lifetime management

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        StartColorUpdates(this);

        base.OnAttachedToVisualTree(e);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        StopColorUpdates(this);
        if (Device != null)
        {
            Device.DeviceUpdated -= DeviceUpdated;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private async Task SetupForDevice()
    {
        lock (_deviceVisualizerLedsLock)
        {
            _deviceVisualizerLeds.Clear();
        }

        if (_oldDevice != null)
        {
            _oldDevice.DeviceUpdated -= DeviceUpdated;
        }

        _oldDevice = Device;
        _renderedFrames = -1;
        if (Device == null)
            return;

        _deviceBounds = MeasureDevice();
        _loading = true;

        Device.DeviceUpdated += DeviceUpdated;

        // Create all the LEDs
        lock (_deviceVisualizerLedsLock)
        {
            foreach (ArtemisLed artemisLed in Device.Leds)
                _deviceVisualizerLeds.Add(new DeviceVisualizerLed(artemisLed));
        }

        // Load the device main image on a background thread
        ArtemisDevice? device = Device;
        try
        {
            _deviceImage = await Task.Run(() => GetDeviceImage(device));
        }
        catch (Exception)
        {
            // ignored
        }

        InvalidateMeasure();
        _loading = false;
    }

    private RenderTargetBitmap? GetDeviceImage(ArtemisDevice device)
    {
        ArtemisLayout? layout = device.Layout;
        if (layout == null)
            return null;

        DeviceImageKey key = GetDeviceImageKey(device, layout);
        lock (BitmapCacheLock)
        {
            if (BitmapCache.TryGetValue(key, out RenderTargetBitmap? existingBitmap))
                return existingBitmap;
        }

        RenderTargetBitmap renderTargetBitmap = layout.RenderLayout(false);
        RenderTargetBitmap? cachedBitmap;
        lock (BitmapCacheLock)
        {
            // Another visualizer of the same device image may have been faster, then it's the one everybody uses
            if (!BitmapCache.TryGetValue(key, out cachedBitmap))
            {
                BitmapCache[key] = renderTargetBitmap;
                return renderTargetBitmap;
            }
        }

        renderTargetBitmap.Dispose();
        return cachedBitmap;
    }

    /// <summary>
    ///     Gets the key of the image of a device in the bitmap cache. Devices with the same layout file share an image only if
    ///     they use the same variant of it and the same logical layout, which picks the images of the LEDs.
    /// </summary>
    internal static DeviceImageKey GetDeviceImageKey(ArtemisDevice device, ArtemisLayout layout)
    {
        return new DeviceImageKey(layout.FilePath, layout.Variant, device.LogicalLayout);
    }

    internal static void ClearBitmapCache()
    {
        lock (BitmapCacheLock)
        {
            BitmapCache.Clear();
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        if (_deviceBounds.Width <= 0 || _deviceBounds.Height <= 0)
            return new Size(0, 0);

        double availableWidth = double.IsInfinity(availableSize.Width) ? _deviceBounds.Width : availableSize.Width;
        double availableHeight = double.IsInfinity(availableSize.Height) ? _deviceBounds.Height : availableSize.Height;
        double bestRatio = Math.Min(availableWidth / _deviceBounds.Width, availableHeight / _deviceBounds.Height);

        return new Size(_deviceBounds.Width * bestRatio, _deviceBounds.Height * bestRatio);
    }

    #endregion

    internal readonly record struct DeviceImageKey(string FilePath, KeyboardLayoutType? Variant, string? LogicalLayout);
}
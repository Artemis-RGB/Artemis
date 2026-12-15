using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Artemis.Core.SkiaSharp;
using Microsoft.Extensions.Logging;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.Core.Services.Core;

/// <summary>
/// An engine drivers an update loop for a set of devices using a graphics context. Every frame it renders the canvas and
/// samples the colors of the attached devices from it.
/// </summary>
internal sealed class SurfaceManager : ISurfaceRenderer, IDisposable
{
    private readonly IRenderer _renderer;
    private readonly TimerUpdateTrigger _updateTrigger;
    private readonly List<ArtemisDevice> _devices = [];
    private readonly RenderOverlays _overlays = new();

    // The Artemis LED of each LED of the device being sampled, only used on the render thread
    private ArtemisLed?[] _artemisLeds = [];

    private SKTexture? _texture;
    private volatile bool _ledsChanged;
    private long _lastRenderDurationTicks;

    public SurfaceManager(IRenderer renderer, IManagedGraphicsContext? graphicsContext, int targetFrameRate, float renderScale, ILoggerFactory? loggerFactory = null)
    {
        _renderer = renderer;
        _updateTrigger = TimerUpdateTrigger.FromRate(targetFrameRate, loggerFactory: loggerFactory);

        GraphicsContext = graphicsContext;
        TargetFrameRate = targetFrameRate;
        RenderScale = renderScale;
        Surface = new RGBSurface(loggerFactory: loggerFactory);
        Surface.AddRenderer(this);

        // The trigger is only added to the surface once rendering is unpaused, adding it starts it
        IsPaused = true;
    }

    public IManagedGraphicsContext? GraphicsContext { get; private set; }
    public int TargetFrameRate { get; private set; }
    public float RenderScale { get; private set; }
    public RGBSurface Surface { get; }

    public bool IsPaused { get; private set; }

    /// <summary>
    ///     Gets the time Artemis took for the last frame: drawing the canvas and sampling the LED colors from it
    /// </summary>
    public TimeSpan LastRenderDuration => TimeSpan.FromTicks(Volatile.Read(ref _lastRenderDurationTicks));

    /// <summary>
    ///     Gets the time the last whole frame took, including RGB.NET's color correction and handing the colors to the devices
    /// </summary>
    public TimeSpan LastFrameDuration => _updateTrigger.LastFrameDuration;

    /// <summary>
    ///     Gets the number of frames skipped since the start because a frame took longer than the target frame rate allows
    /// </summary>
    public long SkippedFrames => _updateTrigger.SkippedFrames;

    /// <summary>
    ///     Shows a color on the given LEDs on top of the rendered frame until the returned object is disposed
    /// </summary>
    public IDisposable AddOverlay(IEnumerable<ArtemisLed> leds, SKColor color)
    {
        return _overlays.Add(leds, color);
    }

    public void AddDevices(IEnumerable<ArtemisDevice> devices)
    {
        List<IRGBDevice> newDevices = [];
        lock (_devices)
        {
            foreach (ArtemisDevice artemisDevice in devices)
            {
                if (_devices.Contains(artemisDevice))
                    continue;
                _devices.Add(artemisDevice);
                newDevices.Add(artemisDevice.RgbDevice);
                artemisDevice.DeviceUpdated += ArtemisDeviceOnDeviceUpdated;
            }
        }

        if (!newDevices.Any())
            return;

        // A device its provider already removed can't be attached anymore, the provider is on its way out
        foreach (IRGBDevice device in newDevices)
        {
            if (device.Surface == null && device.ConnectionState != DeviceConnectionState.Removed)
                Surface.Attach(device);
        }

        _ledsChanged = true;
    }

    public void RemoveDevices(IEnumerable<ArtemisDevice> devices)
    {
        List<IRGBDevice> removedDevices = [];
        lock (_devices)
        {
            foreach (ArtemisDevice artemisDevice in devices)
            {
                if (!_devices.Remove(artemisDevice))
                    continue;
                artemisDevice.DeviceUpdated -= ArtemisDeviceOnDeviceUpdated;
                removedDevices.Add(artemisDevice.RgbDevice);
                _devices.Remove(artemisDevice);
            }
        }

        if (!removedDevices.Any())
            return;

        foreach (IRGBDevice device in removedDevices)
            Surface.Detach(device);
        _ledsChanged = true;
    }

    public bool SetPaused(bool paused)
    {
        if (IsPaused == paused)
            return false;

        if (paused)
            _updateTrigger.Stop();
        else if (!Surface.UpdateTriggers.Contains(_updateTrigger))
            Surface.AddUpdateTrigger(_updateTrigger);
        else
            _updateTrigger.Start();

        IsPaused = paused;
        return true;
    }

    public void UpdateTargetFrameRate(int targetFrameRate)
    {
        TargetFrameRate = targetFrameRate;
        _updateTrigger.Interval = TimeSpan.FromSeconds(1.0 / TargetFrameRate);
    }

    public void UpdateRenderScale(float renderScale)
    {
        RenderScale = renderScale;
        _texture?.Invalidate();
    }

    public void UpdateGraphicsContext(IManagedGraphicsContext? graphicsContext)
    {
        GraphicsContext = graphicsContext;
        _texture?.Invalidate();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        SetPaused(true);
        Surface.RemoveUpdateTrigger(_updateTrigger);

        _updateTrigger.Dispose();
        _texture?.Dispose();
        Surface.Dispose();
    }

    private SKTexture GetTexture()
    {
        SKTexture? texture = _texture;
        if (texture != null && !texture.IsInvalid && !_ledsChanged)
            return texture;

        // Cleared before reading the devices, a change that comes in while this runs is picked up next frame
        _ledsChanged = false;
        (int width, int height) = GetTextureSize();

        lock (_devices)
        {
            // The canvas only has to be replaced if its size, scale or graphics context changed, otherwise only the LEDs
            // sampled from it did
            if (texture == null || texture.IsInvalid || texture.ImageInfo.Width != width || texture.ImageInfo.Height != height)
            {
                texture?.Dispose();
                texture = new SKTexture(GraphicsContext, width, height, RenderScale, _devices);
                _texture = texture;
            }
            else
                texture.UpdateLeds(_devices);
        }

        return texture;
    }

    private (int Width, int Height) GetTextureSize()
    {
        // The canvas starts at the surface origin and reaches the right and bottom edges of the devices. RGB.NET 3 always
        // puts the boundary at the origin, RGB.NET 4 puts it where the devices start, adding both covers either
        Rectangle boundary = Surface.Boundary;
        float evenWidth = boundary.Location.X + boundary.Size.Width;
        if (evenWidth % 2 != 0)
            evenWidth++;
        float evenHeight = boundary.Location.Y + boundary.Size.Height;
        if (evenHeight % 2 != 0)
            evenHeight++;

        int width = Math.Max(1, MathF.Min(evenWidth * RenderScale, 4096).RoundToInt());
        int height = Math.Max(1, MathF.Min(evenHeight * RenderScale, 4096).RoundToInt());
        return (width, height);
    }

    /// <inheritdoc />
    int ISurfaceRenderer.Order => 0;

    /// <inheritdoc />
    void ISurfaceRenderer.Render(in FrameContext context)
    {
        long start = Stopwatch.GetTimestamp();
        SKTexture texture = GetTexture();

        // Prepare a canvas
        SKCanvas canvas = texture.Canvas;
        canvas.Save();

        // Apply scaling if necessary
        if (Math.Abs(texture.RenderScale - 1) > 0.001)
            canvas.Scale(texture.RenderScale);

        // Fresh start!
        canvas.Clear(new SKColor(0, 0, 0));

        try
        {
            _renderer.Render(canvas, context.Time.Delta.TotalSeconds);
        }
        finally
        {
            canvas.RestoreToCount(-1);
            canvas.Flush();
            texture.CopyPixelData();
        }

        foreach (IRGBDevice device in context.Devices)
        {
            Span<Color> colors = context.GetColors(device, out LedCollection leds);
            if (_artemisLeds.Length < leds.Count)
                _artemisLeds = new ArtemisLed?[leds.Count];
            Span<ArtemisLed?> artemisLeds = _artemisLeds.AsSpan(0, leds.Count);

            texture.Sample(leds, colors, artemisLeds);
            _overlays.Apply(device, leds, colors);
            StoreRenderedColors(colors, artemisLeds);
        }

        Volatile.Write(ref _lastRenderDurationTicks, Stopwatch.GetElapsedTime(start).Ticks);

        try
        {
            FrameRendered?.Invoke(this, new FrameRenderedEventArgs(texture, Surface));
        }
        catch
        {
            // ignored
        }
    }

    /// <summary>
    ///     Occurs on the render thread after a frame was rendered and its LED colors were sampled
    /// </summary>
    public event EventHandler<FrameRenderedEventArgs>? FrameRendered;

    /// <summary>
    ///     Keeps the colors for previews, before RGB.NET applies the device's calibration
    /// </summary>
    private static void StoreRenderedColors(ReadOnlySpan<Color> colors, Span<ArtemisLed?> artemisLeds)
    {
        ArtemisDevice? device = null;
        for (int i = 0; i < artemisLeds.Length; i++)
        {
            ArtemisLed? artemisLed = artemisLeds[i];
            if (artemisLed == null)
                continue;

            Color color = colors[i];
            artemisLed.RenderedColor = new SKColor(color.R8, color.G8, color.B8, color.A8);
            device ??= artemisLed.Device;
        }

        device?.OnColorsRendered();
        // Don't keep LEDs of removed devices alive
        artemisLeds.Clear();
    }

    private void ArtemisDeviceOnDeviceUpdated(object? sender, EventArgs e)
    {
        _ledsChanged = true;
    }
}
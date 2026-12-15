using System;
using System.Linq;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.Core;

/// <summary>
///     Represents an RGB LED contained in an <see cref="ArtemisDevice" />
/// </summary>
public class ArtemisLed : CorePropertyChanged
{
    private SKRect _absoluteRectangle;
    private SKRect _rectangle;

    internal ArtemisLed(Led led, ArtemisDevice device)
    {
        RgbLed = led;
        Device = device;
        // RGB.NET applies layout LEDs to device LEDs ignoring the case of their ids, find them the same way
        string ledId = led.Id.ToString();
        Layout = device.Layout?.Leds.FirstOrDefault(l => string.Equals(l.RgbLayout.Id, ledId, StringComparison.OrdinalIgnoreCase));
        Layout?.ApplyCustomLedData(Device);

        CalculateRectangles();
    }

    /// <summary>
    ///     Gets the RGB.NET LED backing this Artemis LED
    /// </summary>
    public Led RgbLed { get; }

    /// <summary>
    ///     Gets the device that contains this LED
    /// </summary>
    public ArtemisDevice Device { get; }

    /// <summary>
    ///     Gets the rectangle covering the LED positioned relative to the<see cref="Device" />
    /// </summary>
    public SKRect Rectangle
    {
        get => _rectangle;
        private set => SetAndNotify(ref _rectangle, value);
    }

    /// <summary>
    ///     Gets the rectangle covering the LED
    /// </summary>
    public SKRect AbsoluteRectangle
    {
        get => _absoluteRectangle;
        private set => SetAndNotify(ref _absoluteRectangle, value);
    }

    /// <summary>
    ///     Gets the layout applied to this LED
    /// </summary>
    public ArtemisLedLayout? Layout { get; internal set; }

    /// <summary>
    ///     Gets the color this LED got in the last rendered frame, including overlays but before the device's calibration
    ///     (<see cref="ArtemisDevice.RedScale" />, <see cref="ArtemisDevice.GreenScale" /> and <see cref="ArtemisDevice.BlueScale" />).
    ///     Use it to preview the LED.
    /// </summary>
    /// <remarks>
    ///     It's set on the render thread every frame and doesn't raise <see cref="CorePropertyChanged.PropertyChanged" />, see
    ///     <see cref="ArtemisDevice.RenderedFrames" /> to find out whether it changed. LEDs that aren't rendered keep their last
    ///     color.
    /// </remarks>
    public SKColor RenderedColor { get; internal set; }

    /// <inheritdoc />
    public override string ToString()
    {
        return RgbLed.ToString();
    }

    internal void CalculateRectangles()
    {
        Rectangle = RenderScale.CreateScaleCompatibleRect(
            RgbLed.Boundary.Location.X,
            RgbLed.Boundary.Location.Y,
            RgbLed.Boundary.Size.Width,
            RgbLed.Boundary.Size.Height
        );
        AbsoluteRectangle = RenderScale.CreateScaleCompatibleRect(
            RgbLed.AbsoluteBoundary.Location.X,
            RgbLed.AbsoluteBoundary.Location.Y,
            RgbLed.AbsoluteBoundary.Size.Width,
            RgbLed.AbsoluteBoundary.Size.Height
        );
    }
}
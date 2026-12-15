using System;
using Artemis.Core;
using Avalonia;
using Avalonia.Media;
using RGB.NET.Core;
using SkiaSharp;
using Color = Avalonia.Media.Color;
using Point = Avalonia.Point;
using SolidColorBrush = Avalonia.Media.SolidColorBrush;

namespace Artemis.UI.Shared;

internal class DeviceVisualizerLed
{
    private readonly SolidColorBrush _fillBrush;
    private readonly Pen _pen;
    private readonly SolidColorBrush _penBrush;
    private SKColor _color;

    public DeviceVisualizerLed(ArtemisLed led)
    {
        Led = led;
        _color = led.RenderedColor;

        _fillBrush = new SolidColorBrush();
        _penBrush = new SolidColorBrush();
        _pen = new Pen(_penBrush) {LineJoin = PenLineJoin.Round};

        CreateLedGeometry();
    }

    public ArtemisLed Led { get; }
    public Geometry? DisplayGeometry { get; private set; }

    /// <summary>
    ///     Takes over the color the LED got in the last rendered frame.
    /// </summary>
    /// <returns><see langword="true" /> if the color changed; otherwise <see langword="false" />.</returns>
    public bool UpdateColor()
    {
        SKColor color = Led.RenderedColor;
        if (color == _color)
            return false;

        _color = color;
        return true;
    }

    public void RenderGeometry(DrawingContext drawingContext)
    {
        if (DisplayGeometry == null)
            return;

        _fillBrush.Color = new Color(100, _color.Red, _color.Green, _color.Blue);
        _penBrush.Color = new Color(255, _color.Red, _color.Green, _color.Blue);

        // Render the LED geometry
        drawingContext.DrawGeometry(_fillBrush, _pen, DisplayGeometry);
    }

    public bool HitTest(Point position)
    {
        return DisplayGeometry != null && DisplayGeometry.FillContains(position);
    }

    private void CreateLedGeometry()
    {
        // The minimum required size for geometry to be created
        if (Led.RgbLed.Size.Width < 2 || Led.RgbLed.Size.Height < 2)
            return;

        switch (Led.RgbLed.Shape)
        {
            case Shape.Custom:
                if (Led.RgbLed.Device.DeviceInfo.DeviceType is RGBDeviceType.Keyboard or RGBDeviceType.Keypad)
                    CreateCustomGeometry(2.0);
                else
                    CreateCustomGeometry(1.0);
                break;
            case Shape.Rectangle:
                if (Led.RgbLed.Device.DeviceInfo.DeviceType is RGBDeviceType.Keyboard or RGBDeviceType.Keypad)
                    CreateKeyCapGeometry();
                else
                    CreateRectangleGeometry();
                break;
            case Shape.Circle:
                CreateCircleGeometry();
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    private void CreateRectangleGeometry()
    {
        DisplayGeometry = new RectangleGeometry(new Rect(Led.RgbLed.Location.X + 0.5, Led.RgbLed.Location.Y + 0.5, Led.RgbLed.Size.Width - 1, Led.RgbLed.Size.Height - 1));
    }

    private void CreateCircleGeometry()
    {
        DisplayGeometry = new EllipseGeometry(new Rect(Led.RgbLed.Location.X + 0.5, Led.RgbLed.Location.Y + 0.5, Led.RgbLed.Size.Width - 1, Led.RgbLed.Size.Height - 1));
    }

    private void CreateKeyCapGeometry()
    {
        DisplayGeometry = new RectangleGeometry(new Rect(Led.RgbLed.Location.X + 1, Led.RgbLed.Location.Y + 1, Led.RgbLed.Size.Width - 2, Led.RgbLed.Size.Height - 2));
    }

    private void CreateCustomGeometry(double deflateAmount)
    {
        try
        {
            if (Led.RgbLed.ShapeData == null)
                return;

            double width = Led.RgbLed.Size.Width - deflateAmount;
            double height = Led.RgbLed.Size.Height - deflateAmount;

            Geometry geometry = Geometry.Parse(Led.RgbLed.ShapeData);
            geometry.Transform = new TransformGroup
            {
                Children =
                [
                    new ScaleTransform(width, height),
                    new TranslateTransform(Led.RgbLed.Location.X + deflateAmount / 2, Led.RgbLed.Location.Y + deflateAmount / 2)
                ]
            };
            DisplayGeometry = geometry;
        }
        catch (Exception)
        {
            CreateRectangleGeometry();
        }
    }
}
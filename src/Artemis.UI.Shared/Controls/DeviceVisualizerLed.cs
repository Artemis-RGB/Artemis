using System;
using System.Collections.Generic;
using Artemis.Core;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using RGB.NET.Core;
using Color = Avalonia.Media.Color;
using Point = Avalonia.Point;
using SolidColorBrush = Avalonia.Media.SolidColorBrush;

namespace Artemis.UI.Shared;

internal class DeviceVisualizerLed
{
    private static readonly IImmutableSolidColorBrush DimBrush = new ImmutableSolidColorBrush(Color.FromArgb(160, 0, 0, 0));
    private static readonly ImmutablePen MarkerPen = new(new ImmutableSolidColorBrush(Color.FromArgb(200, 0, 0, 0)), 0.4);
    private static readonly Dictionary<Color, IImmutableSolidColorBrush> MarkerBrushes = [];
    private readonly SolidColorBrush _fillBrush;
    private readonly Pen _pen;
    private readonly SolidColorBrush _penBrush;

    public DeviceVisualizerLed(ArtemisLed led)
    {
        Led = led;
        
        _fillBrush = new SolidColorBrush();
        _penBrush = new SolidColorBrush();
        _pen = new Pen(_penBrush) {LineJoin = PenLineJoin.Round};

        CreateLedGeometry();
    }

    public ArtemisLed Led { get; }
    public Geometry? DisplayGeometry { get; private set; }
    
    public void RenderGeometry(DrawingContext drawingContext)
    {
        if (DisplayGeometry == null)
            return;

        byte r = Led.RgbLed.Color.GetR();
        byte g = Led.RgbLed.Color.GetG();
        byte b = Led.RgbLed.Color.GetB();
        _fillBrush.Color = new Color(100, r, g, b);
        _penBrush.Color = new Color(255, r, g, b);

        // Render the LED geometry
        drawingContext.DrawGeometry(_fillBrush, _pen, DisplayGeometry);
    }

    /// <summary>
    ///     Darkens the LED, to make highlighted LEDs stand out.
    /// </summary>
    public void RenderDimmed(DrawingContext drawingContext)
    {
        if (DisplayGeometry != null)
            drawingContext.DrawGeometry(DimBrush, null, DisplayGeometry);
    }

    /// <summary>
    ///     Draws a small square per color in the bottom-right corner of the LED, right to left.
    /// </summary>
    public void RenderMarkers(DrawingContext drawingContext, IReadOnlyList<Color> colors)
    {
        if (DisplayGeometry == null || colors.Count == 0)
            return;

        double size = Math.Min(3.5, Math.Min(Led.RgbLed.Size.Width, Led.RgbLed.Size.Height) / 3);
        double inset = size * 0.6;
        double right = Led.RgbLed.Location.X + Led.RgbLed.Size.Width - inset;
        double bottom = Led.RgbLed.Location.Y + Led.RgbLed.Size.Height - inset;
        for (int i = 0; i < colors.Count; i++)
        {
            Rect rect = new(right - size * (i + 1) - i * size * 0.3, bottom - size, size, size);
            if (rect.Left < Led.RgbLed.Location.X)
                break;
            drawingContext.DrawRectangle(GetMarkerBrush(colors[i]), MarkerPen, rect, size / 4, size / 4);
        }
    }

    /// <summary>
    ///     Draws the outline of the LED with the provided pen.
    /// </summary>
    public void RenderOutline(DrawingContext drawingContext, IPen pen)
    {
        if (DisplayGeometry != null)
            drawingContext.DrawGeometry(null, pen, DisplayGeometry);
    }

    private static IImmutableSolidColorBrush GetMarkerBrush(Color color)
    {
        // Rendered on the UI thread only, the cache keeps markers from allocating a brush every frame
        if (!MarkerBrushes.TryGetValue(color, out IImmutableSolidColorBrush? brush))
            MarkerBrushes[color] = brush = new ImmutableSolidColorBrush(color);
        return brush;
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
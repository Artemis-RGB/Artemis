using System;
using System.Collections.Generic;
using System.Linq;
using RGB.NET.Core;

namespace Artemis.Core.Services.Models;

internal class SurfaceArrangementType
{
    public SurfaceArrangementType(SurfaceArrangement surfaceArrangement, RGBDeviceType deviceType, int zIndex)
    {
        SurfaceArrangement = surfaceArrangement;
        DeviceType = deviceType;
        ZIndex = zIndex;
        Configurations = [];
    }

    public SurfaceArrangement SurfaceArrangement { get; }
    public RGBDeviceType DeviceType { get; }
    public int ZIndex { get; }
    public List<SurfaceArrangementConfiguration> Configurations { get; }
    public SurfaceArrangementConfiguration? AppliedConfiguration { get; set; }

    public bool HasDevices(List<ArtemisDevice> devices)
    {
        return devices.Any(d => d.DeviceType == DeviceType);
    }

    public void Arrange(List<ArtemisDevice> devices)
    {
        List<ArtemisDevice> devicesToArrange = devices.Where(d => d.DeviceType == DeviceType).ToList();
        if (!devicesToArrange.Any())
            return;

        AppliedConfiguration = null;
        foreach (SurfaceArrangementConfiguration configuration in Configurations)
        {
            bool applied = configuration.Apply(devicesToArrange, devices);
            if (applied)
            {
                AppliedConfiguration = configuration;
                foreach (ArtemisDevice artemisDevice in devicesToArrange)
                    artemisDevice.ZIndex = ZIndex;
                return;
            }
        }

        // If nothing applied fall back to just basing on whatever is the furthers to the right
        SurfaceArrangementConfiguration fallback = new(
            null,
            HorizontalArrangementPosition.Right,
            VerticalArrangementPosition.Equal,
            10
        ) {SurfaceArrangement = SurfaceArrangement};
        fallback.Apply(devicesToArrange, devices);
        AppliedConfiguration = fallback;
        foreach (ArtemisDevice artemisDevice in devicesToArrange)
            artemisDevice.ZIndex = ZIndex;
    }

    /// <summary>
    ///     Places the new devices of this type next to the devices already arranged, see
    ///     <see cref="SurfaceArrangement.ArrangeNew" />.
    /// </summary>
    public void ArrangeNew(List<ArtemisDevice> newDevices)
    {
        List<ArtemisDevice> devicesToArrange = newDevices.Where(d => d.DeviceType == DeviceType).ToList();
        if (!devicesToArrange.Any())
            return;

        // A configuration without an anchor starts the surface, the surface is there already
        foreach (SurfaceArrangementConfiguration configuration in Configurations.Where(c => c.Anchor != null))
        {
            if (!configuration.Apply(devicesToArrange, SurfaceArrangement.ArrangedDevices))
                continue;

            // Devices may sit on their anchor, like a mouse on its mousepad, but not on anything else
            if (OverlapsOthers(devicesToArrange, configuration.Anchor!))
            {
                foreach (ArtemisDevice artemisDevice in devicesToArrange)
                    SurfaceArrangement.ArrangedDevices.Remove(artemisDevice);
                continue;
            }

            AppliedConfiguration = configuration;
            foreach (ArtemisDevice artemisDevice in devicesToArrange)
                artemisDevice.ZIndex = ZIndex;
            return;
        }

        PlaceRightOfSurface(devicesToArrange);
    }

    /// <summary>
    ///     Places the devices to the right of everything arranged so far, nothing is there.
    /// </summary>
    public void PlaceRightOfSurface(List<ArtemisDevice> devicesToArrange)
    {
        SurfaceArrangementConfiguration fallback = new(
            null,
            HorizontalArrangementPosition.Right,
            VerticalArrangementPosition.Equal,
            10
        ) {SurfaceArrangement = SurfaceArrangement};
        fallback.Apply(devicesToArrange, SurfaceArrangement.ArrangedDevices);
        AppliedConfiguration = fallback;
        foreach (ArtemisDevice artemisDevice in devicesToArrange)
            artemisDevice.ZIndex = ZIndex;
    }

    private bool OverlapsOthers(List<ArtemisDevice> devicesToArrange, SurfaceArrangementType anchor)
    {
        foreach (ArtemisDevice artemisDevice in devicesToArrange)
        {
            Rectangle boundary = artemisDevice.RgbDevice.Boundary;
            foreach (ArtemisDevice other in SurfaceArrangement.ArrangedDevices)
            {
                if (devicesToArrange.Contains(other) || other.DeviceType == anchor.DeviceType)
                    continue;

                Rectangle otherBoundary = other.RgbDevice.Boundary;
                if (boundary.Location.X < otherBoundary.Location.X + otherBoundary.Size.Width &&
                    otherBoundary.Location.X < boundary.Location.X + boundary.Size.Width &&
                    boundary.Location.Y < otherBoundary.Location.Y + otherBoundary.Size.Height &&
                    otherBoundary.Location.Y < boundary.Location.Y + boundary.Size.Height)
                    return true;
            }
        }

        return false;
    }

    public Point GetEdge(HorizontalArrangementPosition horizontalPosition, VerticalArrangementPosition verticalPosition)
    {
        List<ArtemisDevice> devices = SurfaceArrangement.ArrangedDevices.Where(d => d.DeviceType == DeviceType || DeviceType == RGBDeviceType.All).ToList();
        if (!devices.Any())
            return new Point();

        float x = horizontalPosition switch
        {
            HorizontalArrangementPosition.Left => devices.Min(d => d.RgbDevice.Location.X) - (AppliedConfiguration?.MarginLeft ?? 0.0f),
            HorizontalArrangementPosition.Right => devices.Max(d => d.RgbDevice.Location.X + d.RgbDevice.Size.Width) + (AppliedConfiguration?.MarginRight ?? 0.0f),
            HorizontalArrangementPosition.Center => devices.First().RgbDevice.Boundary.Center.X,
            HorizontalArrangementPosition.Equal => devices.First().RgbDevice.Location.X,
            _ => throw new ArgumentOutOfRangeException(nameof(horizontalPosition), horizontalPosition, null)
        };
        float y = verticalPosition switch
        {
            VerticalArrangementPosition.Top => devices.Min(d => d.RgbDevice.Location.Y) - (AppliedConfiguration?.MarginTop ?? 0.0f),
            VerticalArrangementPosition.Bottom => devices.Max(d => d.RgbDevice.Location.Y + d.RgbDevice.Size.Height) + (AppliedConfiguration?.MarginBottom ?? 0.0f),
            VerticalArrangementPosition.Center => devices.First().RgbDevice.Boundary.Center.Y,
            VerticalArrangementPosition.Equal => devices.First().RgbDevice.Location.Y,
            _ => throw new ArgumentOutOfRangeException(nameof(verticalPosition), verticalPosition, null)
        };

        return new Point(x, y);
    }

    public void AddConfiguration(SurfaceArrangementConfiguration surfaceArrangementConfiguration)
    {
        surfaceArrangementConfiguration.SurfaceArrangement = SurfaceArrangement;
        Configurations.Add(surfaceArrangementConfiguration);
    }
}

internal enum HorizontalArrangementPosition
{
    Left,
    Right,
    Equal,
    Center
}

internal enum VerticalArrangementPosition
{
    Top,
    Bottom,
    Equal,
    Center
}
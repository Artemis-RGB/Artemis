using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.Core.Services.Core;

/// <summary>
///     Colors shown on LEDs on top of the rendered frame, see <see cref="IRenderService.AddOverlay" />.
/// </summary>
/// <remarks>
///     Overlays are added and removed from any thread and applied on the render thread, which reads a snapshot. LEDs are
///     remembered by Artemis device and LED id, so an overlay keeps working when a layout recreates the LEDs of its device
///     or the device gets a new RGB.NET device.
/// </remarks>
internal sealed class RenderOverlays
{
    private readonly Lock _lock = new();
    private Overlay[] _overlays = [];

    /// <summary>
    ///     Gets the number of overlays currently shown
    /// </summary>
    public int Count => _overlays.Length;

    /// <summary>
    ///     Shows <paramref name="color" /> on <paramref name="leds" /> until the returned object is disposed
    /// </summary>
    public IDisposable Add(IEnumerable<ArtemisLed> leds, SKColor color)
    {
        Dictionary<ArtemisDevice, HashSet<LedId>> ledIds = leds
            .GroupBy(l => l.Device)
            .ToDictionary(g => g.Key, g => g.Select(l => l.RgbLed.Id).ToHashSet());

        Overlay overlay = new(this, ledIds, color);
        lock (_lock)
            _overlays = [.._overlays, overlay];
        return overlay;
    }

    /// <summary>
    ///     Applies the overlays to the colors sampled for the LEDs of one device
    /// </summary>
    public void Apply(IRGBDevice device, LedCollection leds, Span<Color> colors)
    {
        // Oldest first, so the newest overlay ends up on top
        foreach (Overlay overlay in _overlays)
        {
            if (!overlay.TryGetLedIds(device, out HashSet<LedId>? ledIds))
                continue;

            for (int i = 0; i < leds.Count; i++)
            {
                if (ledIds.Contains(leds[i].Id))
                    colors[i] = overlay.Blend(colors[i]);
            }
        }
    }

    private void Remove(Overlay overlay)
    {
        lock (_lock)
            _overlays = _overlays.Where(o => o != overlay).ToArray();
    }

    private sealed class Overlay : IDisposable
    {
        private readonly RenderOverlays _owner;
        private readonly Dictionary<ArtemisDevice, HashSet<LedId>> _ledIds;
        private readonly float _red;
        private readonly float _green;
        private readonly float _blue;
        private readonly float _alpha;

        public Overlay(RenderOverlays owner, Dictionary<ArtemisDevice, HashSet<LedId>> ledIds, SKColor color)
        {
            _owner = owner;
            _ledIds = ledIds;
            _red = color.Red / 255f;
            _green = color.Green / 255f;
            _blue = color.Blue / 255f;
            _alpha = color.Alpha / 255f;
        }

        public bool TryGetLedIds(IRGBDevice device, [NotNullWhen(true)] out HashSet<LedId>? ledIds)
        {
            // Compared by the current RGB.NET device of each Artemis device
            foreach ((ArtemisDevice artemisDevice, HashSet<LedId> ids) in _ledIds)
            {
                if (artemisDevice.RgbDevice != device)
                    continue;

                ledIds = ids;
                return true;
            }

            ledIds = null;
            return false;
        }

        public Color Blend(Color color)
        {
            float remaining = 1f - _alpha;
            return new Color(1f, _red * _alpha + color.R * remaining, _green * _alpha + color.G * remaining, _blue * _alpha + color.B * remaining);
        }

        public void Dispose()
        {
            _owner.Remove(this);
        }
    }
}

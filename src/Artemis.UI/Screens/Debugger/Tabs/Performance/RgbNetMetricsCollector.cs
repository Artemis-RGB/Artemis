using System;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading;
using RGB.NET.Core;

namespace Artemis.UI.Screens.Debugger.Performance;

/// <summary>
///     Listens to the metrics RGB.NET reports and sums them up per instrument and tag combination.
/// </summary>
/// <remarks>
///     RGB.NET only takes measurements while a listener is attached, so this costs nothing while no collector exists.
///     Measurements arrive on the render thread and on the update threads of the device providers.
/// </remarks>
public sealed class RgbNetMetricsCollector : IDisposable
{
    private readonly Lock _lock = new();
    private readonly Dictionary<MetricKey, Entry> _entries = new();
    private readonly MeterListener _listener;

    public RgbNetMetricsCollector()
    {
        _listener = new MeterListener();
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == RGBNetMetrics.METER_NAME)
                listener.EnableMeasurementEvents(instrument);
        };
        _listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Record(instrument, value, tags));
        _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument, value, tags));
        _listener.Start();
    }

    /// <summary>
    ///     Copies the current values of every metric seen since the collector was created or reset.
    /// </summary>
    public List<RgbNetMetric> GetMetrics()
    {
        lock (_lock)
        {
            return _entries.Values.Select(e => new RgbNetMetric(e.Name, e.Source, e.Description, e.Unit, e.IsDuration, e.Count, e.Sum, e.Min, e.Max, e.Last)).ToList();
        }
    }

    /// <summary>
    ///     Forgets all values seen so far.
    /// </summary>
    public void Reset()
    {
        lock (_lock)
        {
            _entries.Clear();
        }
    }

    public void Dispose()
    {
        _listener.Dispose();
    }

    private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        // RGB.NET tags with at most three values; they are cached strings, so the key doesn't allocate
        MetricKey key = new(instrument, tags.Length > 0 ? tags[0].Value : null, tags.Length > 1 ? tags[1].Value : null, tags.Length > 2 ? tags[2].Value : null);

        lock (_lock)
        {
            if (!_entries.TryGetValue(key, out Entry? entry))
            {
                entry = new Entry(instrument, GetSource(tags));
                _entries.Add(key, entry);
            }

            entry.Add(value);
        }
    }

    private static string GetSource(ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        List<string> values = [];
        foreach (KeyValuePair<string, object?> tag in tags)
        {
            if (tag.Value?.ToString() is { Length: > 0 } value)
                values.Add(value);
        }

        return string.Join(" / ", values);
    }

    private readonly record struct MetricKey(Instrument Instrument, object? Tag1, object? Tag2, object? Tag3);

    private sealed class Entry(Instrument instrument, string source)
    {
        public string Name { get; } = instrument.Name;
        public string Source { get; } = source;
        public string? Description { get; } = instrument.Description;
        public string? Unit { get; } = instrument.Unit;
        public bool IsDuration { get; } = instrument is Histogram<double>;

        public long Count { get; private set; }
        public double Sum { get; private set; }
        public double Min { get; private set; } = double.MaxValue;
        public double Max { get; private set; } = double.MinValue;
        public double Last { get; private set; }

        public void Add(double value)
        {
            Count++;
            Sum += value;
            Last = value;
            if (value < Min) Min = value;
            if (value > Max) Max = value;
        }
    }
}

/// <summary>
///     The values of one RGB.NET metric for one tag combination.
/// </summary>
/// <param name="Name">The name of the instrument, for example <c>rgbnet.device.writes</c>.</param>
/// <param name="Source">The tag values, for example the renderer or the provider and device.</param>
/// <param name="Description">The description RGB.NET gives the instrument.</param>
/// <param name="Unit">The unit of the values; durations are in seconds.</param>
/// <param name="IsDuration">Whether the metric is a duration (histogram) instead of a counter.</param>
/// <param name="Count">The number of measurements.</param>
/// <param name="Sum">The sum of all measurements; for counters, the total.</param>
/// <param name="Min">The smallest measurement.</param>
/// <param name="Max">The largest measurement.</param>
/// <param name="Last">The latest measurement.</param>
public readonly record struct RgbNetMetric(string Name, string Source, string? Description, string? Unit, bool IsDuration, long Count, double Sum, double Min, double Max, double Last);

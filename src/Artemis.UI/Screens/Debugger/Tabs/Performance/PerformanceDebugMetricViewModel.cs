using System;
using System.Diagnostics;
using Artemis.UI.Shared;
using PropertyChanged.SourceGenerator;

namespace Artemis.UI.Screens.Debugger.Performance;

public partial class PerformanceDebugMetricViewModel : ViewModelBase
{
    [Notify] private string? _last;
    [Notify] private string? _min;
    [Notify] private string? _max;
    [Notify] private string? _average;
    [Notify] private string? _count;
    [Notify] private string? _total;
    [Notify] private string? _perSecond;

    private double _previousTotal;
    private long _previousTimestamp;

    public PerformanceDebugMetricViewModel(RgbNetMetric metric, long timestamp)
    {
        Name = metric.Name;
        Source = metric.Source;
        Description = metric.Description;
        _previousTotal = metric.Sum;
        _previousTimestamp = timestamp;
        Update(metric, timestamp);
    }

    public string Name { get; }
    public string Source { get; }
    public string? Description { get; }

    public void Update(RgbNetMetric metric, long timestamp)
    {
        Count = metric.Count.ToString();
        if (metric.IsDuration)
        {
            Last = FormatDuration(metric.Last);
            Min = FormatDuration(metric.Min);
            Max = FormatDuration(metric.Max);
            Average = FormatDuration(metric.Count > 0 ? metric.Sum / metric.Count : 0);
            return;
        }

        Total = metric.Sum.ToString("N0");

        TimeSpan elapsed = Stopwatch.GetElapsedTime(_previousTimestamp, timestamp);
        if (elapsed > TimeSpan.Zero)
        {
            PerSecond = ((metric.Sum - _previousTotal) / elapsed.TotalSeconds).ToString("N1");
            _previousTotal = metric.Sum;
            _previousTimestamp = timestamp;
        }
    }

    // RGB.NET reports durations in seconds
    private static string FormatDuration(double seconds) => $"{seconds * 1000:0.000} ms";
}

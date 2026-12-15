using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using System.Threading;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.Shared;
using Avalonia.Threading;
using PropertyChanged.SourceGenerator;
using ReactiveUI;

namespace Artemis.UI.Screens.Debugger.Performance;

public partial class PerformanceDebugViewModel : ActivatableViewModelBase
{
    private readonly IRenderService _renderService;
    private readonly IPluginManagementService _pluginManagementService;
    private readonly DispatcherTimer _updateTimer;
    private readonly Dictionary<(string Name, string Source), PerformanceDebugMetricViewModel> _metrics = new();
    private RgbNetMetricsCollector? _metricsCollector;
    [Notify] private double _currentFps;
    [Notify] private string? _renderer;
    [Notify] private int _renderHeight;
    [Notify] private int _renderWidth;
    [Notify] private double _renderTime;
    [Notify] private double _frameTime;
    [Notify] private long _skippedFrames;

    // Written on the render thread, shown by the update timer
    private int _canvasWidth;
    private int _canvasHeight;

    public PerformanceDebugViewModel(IRenderService renderService, IPluginManagementService pluginManagementService)
    {
        _renderService = renderService;
        _pluginManagementService = pluginManagementService;
        _updateTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => Update());

        DisplayName = "Performance";
        ResetMetrics = ReactiveCommand.Create(ExecuteResetMetrics);

        this.WhenActivated(disposables =>
        {
            Observable.FromEventPattern<PluginFeatureEventArgs>(x => pluginManagementService.PluginFeatureEnabled += x, x => pluginManagementService.PluginFeatureEnabled -= x)
                .Subscribe(_ => Repopulate())
                .DisposeWith(disposables);
            Observable.FromEventPattern<PluginFeatureEventArgs>(x => pluginManagementService.PluginFeatureDisabled += x, x => pluginManagementService.PluginFeatureDisabled -= x)
                .Subscribe(_ => Repopulate())
                .DisposeWith(disposables);
            Observable.FromEventPattern<PluginEventArgs>(x => pluginManagementService.PluginEnabled += x, x => pluginManagementService.PluginEnabled -= x)
                .Subscribe(_ => Repopulate())
                .DisposeWith(disposables);
            Observable.FromEventPattern<PluginEventArgs>(x => pluginManagementService.PluginDisabled += x, x => pluginManagementService.PluginDisabled -= x)
                .Subscribe(_ => Repopulate())
                .DisposeWith(disposables);

            HandleActivation();
            PopulateItems();
            _metricsCollector = new RgbNetMetricsCollector();
            _updateTimer.Start();

            Disposable.Create(() =>
            {
                _updateTimer.Stop();
                _metricsCollector?.Dispose();
                _metricsCollector = null;
                ClearMetrics();
                Items.Clear();
                HandleDeactivation();
            }).DisposeWith(disposables);
        });
    }

    public ObservableCollection<PerformanceDebugPluginViewModel> Items { get; } = [];
    public ObservableCollection<PerformanceDebugMetricViewModel> Durations { get; } = [];
    public ObservableCollection<PerformanceDebugMetricViewModel> Counters { get; } = [];
    public ReactiveCommand<Unit, Unit> ResetMetrics { get; }
    
    private void HandleActivation()
    {
        Renderer = _renderService.GraphicsContext?.GetType().Name ?? "Software";
        _renderService.FrameRendered += RenderServiceOnFrameRendered;
    }

    private void HandleDeactivation()
    {
        _renderService.FrameRendered -= RenderServiceOnFrameRendered;
    }

    private void PopulateItems()
    {
        foreach (PerformanceDebugPluginViewModel performanceDebugPluginViewModel in _pluginManagementService.GetAllPlugins()
                     .Where(p => p.IsEnabled && p.Profilers.Any(pr => pr.Measurements.Any()))
                     .OrderBy(p => p.Info.Name)
                     .Select(p => new PerformanceDebugPluginViewModel(p)))
            Items.Add(performanceDebugPluginViewModel);
    }

    private void Repopulate()
    {
        Items.Clear();
        PopulateItems();
    }

    private void Update()
    {
        CurrentFps = _renderService.FrameRate;
        RenderWidth = Volatile.Read(ref _canvasWidth);
        RenderHeight = Volatile.Read(ref _canvasHeight);
        RenderTime = _renderService.RenderTime.TotalMilliseconds;
        FrameTime = _renderService.FrameTime.TotalMilliseconds;
        SkippedFrames = _renderService.SkippedFrames;

        foreach (PerformanceDebugPluginViewModel viewModel in Items)
            viewModel.Update();

        UpdateMetrics();
    }

    private void UpdateMetrics()
    {
        if (_metricsCollector == null)
            return;

        long timestamp = Stopwatch.GetTimestamp();
        foreach (RgbNetMetric metric in _metricsCollector.GetMetrics())
        {
            if (_metrics.TryGetValue((metric.Name, metric.Source), out PerformanceDebugMetricViewModel? viewModel))
            {
                viewModel.Update(metric, timestamp);
                continue;
            }

            viewModel = new PerformanceDebugMetricViewModel(metric, timestamp);
            _metrics.Add((metric.Name, metric.Source), viewModel);
            InsertSorted(metric.IsDuration ? Durations : Counters, viewModel);
        }
    }

    private static void InsertSorted(ObservableCollection<PerformanceDebugMetricViewModel> collection, PerformanceDebugMetricViewModel viewModel)
    {
        int index = 0;
        while (index < collection.Count && Compare(collection[index], viewModel) < 0)
            index++;
        collection.Insert(index, viewModel);

        static int Compare(PerformanceDebugMetricViewModel a, PerformanceDebugMetricViewModel b)
        {
            int result = string.CompareOrdinal(a.Name, b.Name);
            return result != 0 ? result : string.Compare(a.Source, b.Source, StringComparison.OrdinalIgnoreCase);
        }
    }

    private void ExecuteResetMetrics()
    {
        _metricsCollector?.Reset();
        ClearMetrics();
    }

    private void ClearMetrics()
    {
        _metrics.Clear();
        Durations.Clear();
        Counters.Clear();
    }

    private void RenderServiceOnFrameRendered(object? sender, FrameRenderedEventArgs e)
    {
        Volatile.Write(ref _canvasWidth, e.ImageInfo.Width);
        Volatile.Write(ref _canvasHeight, e.ImageInfo.Height);
    }
}
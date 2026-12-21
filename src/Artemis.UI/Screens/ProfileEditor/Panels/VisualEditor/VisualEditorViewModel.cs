using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.DryIoc.Factories;
using Artemis.UI.Screens.ProfileEditor.VisualEditor.Visualizers;
using Artemis.UI.Shared;
using Artemis.UI.Shared.Services.ProfileEditor;
using DynamicData;
using DynamicData.Binding;
using PropertyChanged.SourceGenerator;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.VisualEditor;

public partial class VisualEditorViewModel : ActivatableViewModelBase
{
    private readonly IDeviceService _deviceService;
    private readonly SourceList<IVisualizerViewModel> _visualizers;
    private readonly IProfileEditorVmFactory _vmFactory;
    private ObservableAsPropertyHelper<ProfileConfiguration?>? _profileConfiguration;
    private ObservableAsPropertyHelper<bool>? _suspendedEditing;
    [Notify] private ReadOnlyObservableCollection<IToolViewModel>? _tools;

    public VisualEditorViewModel(IProfileEditorService profileEditorService, IDeviceService deviceService, IProfileEditorVmFactory vmFactory)
    {
        _deviceService = deviceService;
        _vmFactory = vmFactory;
        _visualizers = new SourceList<IVisualizerViewModel>();
        _visualizers.Connect()
            .Sort(SortExpressionComparer<IVisualizerViewModel>.Ascending(vm => vm.Order))
            .Bind(out ReadOnlyObservableCollection<IVisualizerViewModel> visualizers)
            .Subscribe();

        Devices = new ObservableCollection<ArtemisDevice>(deviceService.EnabledDevices.OrderBy(d => d.ZIndex));
        Visualizers = visualizers;

        this.WhenActivated(d =>
        {
            // Device events are raised on the device worker
            Observable.Merge(
                    Observable.FromEventPattern<DeviceEventArgs>(x => deviceService.DeviceAdded += x, x => deviceService.DeviceAdded -= x),
                    Observable.FromEventPattern<DeviceEventArgs>(x => deviceService.DeviceRemoved += x, x => deviceService.DeviceRemoved -= x),
                    Observable.FromEventPattern<DeviceEventArgs>(x => deviceService.DeviceEnabled += x, x => deviceService.DeviceEnabled -= x),
                    Observable.FromEventPattern<DeviceEventArgs>(x => deviceService.DeviceDisabled += x, x => deviceService.DeviceDisabled -= x))
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(_ => UpdateDevices())
                .DisposeWith(d);
            // Devices may have changed while the editor wasn't shown, the surface editor may have changed their order
            UpdateDevices();

            _profileConfiguration = profileEditorService.ProfileConfiguration.ToProperty(this, vm => vm.ProfileConfiguration).DisposeWith(d);
            _suspendedEditing = profileEditorService.SuspendedEditing.ToProperty(this, vm => vm.SuspendedEditing).DisposeWith(d);
            profileEditorService.ProfileConfiguration.Subscribe(CreateVisualizers).DisposeWith(d);

            this.WhenAnyValue(vm => vm.ProfileConfiguration)
                .Select(p => p?.Profile)
                .Select(p => p != null
                    ? Observable.FromEventPattern<ProfileElementEventArgs>(x => p.DescendentAdded += x, x => p.DescendentAdded -= x)
                    : Observable.Never<EventPattern<ProfileElementEventArgs>>())
                .Switch()
                .Subscribe(AddElement)
                .DisposeWith(d);
            this.WhenAnyValue(vm => vm.ProfileConfiguration)
                .Select(p => p?.Profile)
                .Select(p => p != null
                    ? Observable.FromEventPattern<ProfileElementEventArgs>(x => p.DescendentRemoved += x, x => p.DescendentRemoved -= x)
                    : Observable.Never<EventPattern<ProfileElementEventArgs>>())
                .Switch()
                .Subscribe(RemoveElement)
                .DisposeWith(d);
        });
    }

    public ProfileConfiguration? ProfileConfiguration => _profileConfiguration?.Value;
    public bool SuspendedEditing => _suspendedEditing?.Value ?? false;

    public ReadOnlyObservableCollection<IVisualizerViewModel> Visualizers { get; }
    public ObservableCollection<ArtemisDevice> Devices { get; }

    public void SetTools(SourceList<IToolViewModel> tools)
    {
        tools.Connect()
            .AutoRefreshOnObservable(t => t.WhenAnyValue(vm => vm.IsSelected))
            .Filter(t => t.IsSelected)
            .Bind(out ReadOnlyObservableCollection<IToolViewModel> selectedTools)
            .Subscribe();
        Tools = selectedTools;
    }

    public void RequestAutoFit()
    {
        AutoFitRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? AutoFitRequested;

    private void UpdateDevices()
    {
        List<ArtemisDevice> devices = _deviceService.EnabledDevices.OrderBy(d => d.ZIndex).ToList();

        // Change only what changed, so the visualizers of the other devices are kept
        for (int index = Devices.Count - 1; index >= 0; index--)
        {
            if (!devices.Contains(Devices[index]))
                Devices.RemoveAt(index);
        }

        for (int index = 0; index < devices.Count; index++)
        {
            int current = Devices.IndexOf(devices[index]);
            if (current == -1)
                Devices.Insert(index, devices[index]);
            else if (current != index)
                Devices.Move(current, index);
        }
    }

    private void RemoveElement(EventPattern<ProfileElementEventArgs> eventPattern)
    {
        List<IVisualizerViewModel> visualizers = Visualizers.Where(v => v.ProfileElement == eventPattern.EventArgs.ProfileElement).ToList();
        if (visualizers.Any())
            _visualizers.RemoveMany(visualizers);
    }

    private void AddElement(EventPattern<ProfileElementEventArgs> eventPattern)
    {
        if (eventPattern.EventArgs.ProfileElement is Layer layer)
            _visualizers.Edit(list => CreateVisualizer(list, layer));
    }

    private void CreateVisualizers(ProfileConfiguration? profileConfiguration)
    {
        _visualizers.Edit(list =>
        {
            list.Clear();
            if (profileConfiguration?.Profile == null)
                return;
            foreach (Layer layer in profileConfiguration.Profile.GetAllLayers())
                CreateVisualizer(list, layer);
        });
    }

    private void CreateVisualizer(ICollection<IVisualizerViewModel> visualizerViewModels, Layer layer)
    {
        visualizerViewModels.Add(_vmFactory.LayerShapeVisualizerViewModel(layer));
        visualizerViewModels.Add(_vmFactory.LayerVisualizerViewModel(layer));
    }
}
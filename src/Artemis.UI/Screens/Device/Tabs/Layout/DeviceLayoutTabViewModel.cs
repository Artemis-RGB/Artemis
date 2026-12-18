using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Artemis.Core;
using Artemis.UI.Screens.Device.Layout.LayoutProviders;
using Artemis.UI.Shared;
using Artemis.UI.Shared.Services;
using Artemis.UI.Shared.Services.Builders;
using PropertyChanged.SourceGenerator;
using ReactiveUI;
using RGB.NET.Core;
using RGB.NET.Layout;

namespace Artemis.UI.Screens.Device.Layout;

public partial class DeviceLayoutTabViewModel : ActivatableViewModelBase
{
    [Notify] private ILayoutProviderViewModel? _selectedLayoutProvider;

    private readonly IWindowService _windowService;
    private readonly INotificationService _notificationService;

    public DeviceLayoutTabViewModel(IWindowService windowService, INotificationService notificationService, ArtemisDevice device, List<ILayoutProviderViewModel> layoutProviders)
    {
        _windowService = windowService;
        _notificationService = notificationService;

        Device = device;
        DisplayName = "Layout";
        DefaultLayoutPath = Device.DeviceProvider.LoadLayout(Device).FilePath;

        LayoutProviders = new ObservableCollection<ILayoutProviderViewModel>(layoutProviders);
        foreach (ILayoutProviderViewModel layoutProviderViewModel in layoutProviders)
        {
            layoutProviderViewModel.Device = Device;
            if (layoutProviderViewModel.Provider.IsMatch(Device))
                SelectedLayoutProvider = layoutProviderViewModel;
        }

        // When changing device provider to one that isn't currently on the device, apply it to the device immediately
        this.WhenAnyValue(vm => vm.SelectedLayoutProvider).Subscribe(l =>
        {
            if (l != null && !l.Provider.IsMatch(Device))
                l.Apply();
        });
    }

    public ArtemisDevice Device { get; }
    public ObservableCollection<ILayoutProviderViewModel> LayoutProviders { get; set; }

    public string DefaultLayoutPath { get; }

    public string? ImagePath => Device.Layout?.Image?.LocalPath;

    public async Task ExportLayout()
    {
        // Layouts are exported as JSON. A keyboard layout without variants for other physical layouts, like one converted from
        // an XML layout or created from the device, only describes the physical layout the keyboard has now and is named after it
        ArtemisLayout? layout = Device.Layout?.IsValid == true ? Device.Layout : null;
        string fileName = GetLayoutName();
        if (Device.RgbDevice.DeviceInfo.DeviceType == RGBDeviceType.Keyboard && (layout == null || layout.RgbLayout.Variants.IsEmpty))
            fileName = $"{fileName}-{Device.PhysicalLayout.ToString().ToUpper()}";

        string layoutDir = Constants.LayoutsFolder;
        string directory = Path.Combine(
            layoutDir,
            Device.RgbDevice.DeviceInfo.Manufacturer,
            Device.DeviceType.ToString()
        );
        Directory.CreateDirectory(directory);

        string? result = await _windowService.CreateSaveFileDialog()
            .HavingFilter(f => f.WithExtension("json").WithName("Artemis layout"))
            .WithDirectory(directory)
            .WithInitialFileName($"{fileName}.json")
            .ShowAsync();

        if (result == null)
            return;

        if (layout != null)
            layout.Export(result);
        else
            DeviceLayoutSerializer.Save(CreateLayoutFromDevice(), result);

        _notificationService.CreateNotification()
            .WithMessage("Layout exported")
            .WithTimeout(TimeSpan.FromSeconds(5))
            .WithSeverity(NotificationSeverity.Success)
            .Show();
    }

    private string GetLayoutName()
    {
        // Plugins built before layouts could be JSON return the name with an extension
        string name = Device.DeviceProvider.GetDeviceLayoutName(Device);
        string extension = Path.GetExtension(name);
        return extension.Equals(".xml", StringComparison.OrdinalIgnoreCase) || extension.Equals(".json", StringComparison.OrdinalIgnoreCase) ? name[..^extension.Length] : name;
    }

    /// <summary>
    ///     Creates a layout of the device as it is now, without images
    /// </summary>
    private DeviceLayout CreateLayoutFromDevice()
    {
        return new DeviceLayout
        {
            Name = $"{Device.RgbDevice.DeviceInfo.Manufacturer} {Device.RgbDevice.DeviceInfo.Model}",
            Author = "Artemis",
            Type = Device.DeviceType,
            Vendor = Device.RgbDevice.DeviceInfo.Manufacturer,
            Model = Device.RgbDevice.DeviceInfo.Model,
            Width = Device.Rectangle.Width,
            Height = Device.Rectangle.Height,
            Leds = [..Device.Leds.Select(l => new LedLayout
            {
                Id = l.RgbLed.Id.ToString(),
                Shape = l.RgbLed.Shape,
                ShapeData = l.RgbLed.ShapeData,
                X = l.Rectangle.Left,
                Y = l.Rectangle.Top,
                Width = l.Rectangle.Width,
                Height = l.Rectangle.Height
            })]
        };
    }

    public void ShowCopiedNotification()
    {
        _notificationService.CreateNotification()
            .WithTitle("Copied!")
            .WithSeverity(NotificationSeverity.Informational)
            .Show();
    }
}
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Artemis.Core;
using Artemis.UI.Screens.Device.Layout.LayoutProviders;
using Artemis.UI.Shared;
using Artemis.UI.Shared.Services;
using Artemis.UI.Shared.Services.Builders;
using PropertyChanged.SourceGenerator;
using ReactiveUI;
using RGB.NET.Core;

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
        // A layout is exported in its own format, one created from the device as XML. JSON layouts contain the variants for
        // other physical layouts, XML layouts of keyboards have a file per physical layout
        ArtemisLayout? layout = Device.Layout?.IsValid == true ? Device.Layout : null;
        string extension = layout != null && Path.GetExtension(layout.FilePath).Equals(".json", StringComparison.OrdinalIgnoreCase) ? "json" : "xml";
        string fileName = GetLayoutName();
        if (extension == "xml" && Device.RgbDevice.DeviceInfo.DeviceType == RGBDeviceType.Keyboard)
            fileName = $"{fileName}-{Device.PhysicalLayout.ToString().ToUpper()}";

        string layoutDir = Constants.LayoutsFolder;
        string directory = Path.Combine(
            layoutDir,
            Device.RgbDevice.DeviceInfo.Manufacturer,
            Device.DeviceType.ToString()
        );
        Directory.CreateDirectory(directory);

        string? result = await _windowService.CreateSaveFileDialog()
            .HavingFilter(f => f.WithExtension(extension).WithName("Artemis layout"))
            .WithDirectory(directory)
            .WithInitialFileName($"{fileName}.{extension}")
            .ShowAsync();

        if (result == null)
            return;

        if (layout != null)
        {
            File.Copy(layout.FilePath, result, true);
        }
        else
        {
            await using FileStream stream = File.Create(result);
            await CreateLayoutFromDevice().SaveAsync(stream, SaveOptions.None, CancellationToken.None);
        }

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
    ///     Creates an XML layout of the device as it is now. RGB.NET 4 can only save JSON layouts, which Artemis doesn't load yet.
    /// </summary>
    private XDocument CreateLayoutFromDevice()
    {
        static string Format(float value) => value.ToString(CultureInfo.InvariantCulture);

        XElement leds = new("Leds", Device.Leds.Select(l => new XElement("Led",
            new XAttribute("Id", l.RgbLed.Id),
            new XElement("X", Format(l.Rectangle.Left)),
            new XElement("Y", Format(l.Rectangle.Top)),
            new XElement("Width", $"{Format(l.Rectangle.Width)}mm"),
            new XElement("Height", $"{Format(l.Rectangle.Height)}mm")
        )));

        return new XDocument(new XElement("Device",
            new XElement("Author", "Artemis"),
            new XElement("Type", Device.DeviceType),
            new XElement("Vendor", Device.RgbDevice.DeviceInfo.Manufacturer),
            new XElement("Model", Device.RgbDevice.DeviceInfo.Model),
            new XElement("Width", Format(Device.Rectangle.Width)),
            new XElement("Height", Format(Device.Rectangle.Height)),
            leds
        ));
    }

    public void ShowCopiedNotification()
    {
        _notificationService.CreateNotification()
            .WithTitle("Copied!")
            .WithSeverity(NotificationSeverity.Informational)
            .Show();
    }
}
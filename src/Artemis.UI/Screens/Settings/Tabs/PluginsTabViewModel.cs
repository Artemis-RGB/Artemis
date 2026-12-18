using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.DryIoc.Factories;
using Artemis.UI.Screens.Plugins;
using Artemis.UI.Shared.Routing;
using Artemis.UI.Shared.Services;
using Artemis.UI.Shared.Services.Builders;
using ReactiveUI.Avalonia;
using DynamicData;
using DynamicData.Binding;
using PropertyChanged.SourceGenerator;
using ReactiveUI;

namespace Artemis.UI.Screens.Settings;

public partial class PluginsTabViewModel : RoutableScreen
{
    private readonly INotificationService _notificationService;
    private readonly IRouter _router;
    private readonly IPluginManagementService _pluginManagementService;
    private readonly IWindowService _windowService;
    [Notify] private string? _searchPluginInput;

    public PluginsTabViewModel(IRouter router, IPluginManagementService pluginManagementService, INotificationService notificationService, IWindowService windowService,
        ISettingsVmFactory settingsVmFactory)
    {
        _router = router;
        _pluginManagementService = pluginManagementService;
        _notificationService = notificationService;
        _windowService = windowService;

        DisplayName = "Plugins";

        SourceList<PluginInfo> pluginInfos = new();
        IObservable<Func<PluginInfo, bool>> pluginFilter = this.WhenAnyValue(vm => vm.SearchPluginInput).Throttle(TimeSpan.FromMilliseconds(100)).Select(CreatePredicate);

        pluginInfos.Connect()
            .Filter(pluginFilter)
            .Sort(SortExpressionComparer<PluginInfo>.Ascending(p => p.Name))
            .Transform(settingsVmFactory.PluginSettingsViewModel)
            .ObserveOn(AvaloniaScheduler.Instance)
            .Bind(out ReadOnlyObservableCollection<PluginSettingsViewModel> pluginViewModels)
            .Subscribe();
        Plugins = pluginViewModels;

        this.WhenActivated(d =>
        {
            pluginInfos.AddRange(_pluginManagementService.GetAllPluginInfo());
            Observable.FromEventPattern<PluginEventArgs>(x => _pluginManagementService.PluginLoaded += x, x => _pluginManagementService.PluginLoaded -= x)
                .Subscribe(a =>
                {
                    pluginInfos.Edit(l =>
                    {
                        if (!l.Contains(a.EventArgs.Plugin.Info))
                            l.Add(a.EventArgs.Plugin.Info);
                    });
                })
                .DisposeWith(d);
            Observable.FromEventPattern<PluginEventArgs>(x => _pluginManagementService.PluginUnloaded += x, x => _pluginManagementService.PluginUnloaded -= x)
                .Subscribe(a => pluginInfos.Remove(a.EventArgs.Plugin.Info))
                .DisposeWith(d);
            Disposable.Create(() => pluginInfos.Clear()).DisposeWith(d);
        });
        ImportPlugin = ReactiveCommand.CreateFromTask(ExecuteImportPlugin);
    }

    public ReadOnlyObservableCollection<PluginSettingsViewModel> Plugins { get; }
    public ReactiveCommand<Unit, Unit> ImportPlugin { get; }

    public void OpenUrl(string url)
    {
        Utilities.OpenUrl(url);
    }

    private async Task ExecuteImportPlugin()
    {
        string[]? files = await _windowService.CreateOpenFileDialog().WithTitle("Import Artemis plugin").HavingFilter(f => f.WithExtension("zip").WithName("ZIP files")).ShowAsync();
        if (files == null)
            return;

        try
        {
            Plugin? plugin = _pluginManagementService.ImportPlugin(files[0]);
            if (plugin == null)
            {
                await _windowService.ShowConfirmContentDialog("Failed to import plugin", "Make sure it is compatible with the current platform.", "Close", null);
                return;
            }

            SearchPluginInput = plugin.Info.Name;

            // Wait for the VM to be created asynchronously (it would be better to respond to some event here)
            await Task.Delay(200);
            // Enable it via the VM to enable the prerequisite dialog
            PluginSettingsViewModel? settingsViewModel = Plugins.FirstOrDefault(i => i.PluginViewModel.Plugin == plugin);
            if (settingsViewModel != null && !settingsViewModel.PluginViewModel.IsEnabled)
                await settingsViewModel.PluginViewModel.UpdateEnabled(true);

            _notificationService.CreateNotification()
                .WithTitle("Plugin imported")
                .WithMessage($"Added the '{plugin.Info.Name}' plugin")
                .WithSeverity(NotificationSeverity.Success)
                .Show();
        }
        catch (ArtemisPluginIncompatibleException e)
        {
            await _windowService.ShowConfirmContentDialog("Failed to import plugin", $"{e.PluginInfo.Name} can't be used here. {e.Message}.", "Close", null);
        }
        catch (Exception e)
        {
            await _windowService.ShowConfirmContentDialog("Failed to import plugin", "Make sure the selected ZIP file is a valid Artemis plugin.\r\n" + e.Message, "Close", null);
        }
    }

    private Func<PluginInfo, bool> CreatePredicate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return _ => true;

        return data => data.MatchesSearch(text) || (data.Plugin != null && data.Plugin.Features.Any(f => f.MatchesSearch(text)));
    }

    public async Task GetMorePlugins()
    {
        await _router.Navigate("workshop/entries/plugins");
    }
}
using Artemis.Storage.Legacy;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using ReactiveUI.Avalonia;
using DryIoc;
using ReactiveUI;

namespace Artemis.UI.MacOS;

public class App : Application
{
    private IContainer? _container;

    public override void Initialize()
    {
        _container = ArtemisBootstrapper.Bootstrap(this);
        
        Program.CreateLogger(_container);
        LegacyMigrationService.MigrateToSqlite(_container);
        
        RxSchedulers.MainThreadScheduler = AvaloniaScheduler.Instance;
        AvaloniaXamlLoader.Load(this);
#if DEBUG
        this.AttachDeveloperTools();
#endif
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (Design.IsDesignMode)
            return;

        ArtemisBootstrapper.Initialize();
    }
}
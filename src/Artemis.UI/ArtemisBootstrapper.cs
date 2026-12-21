using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reactive;
using Artemis.Core;
using Artemis.Core.DryIoc;
using Artemis.UI.DryIoc;
using Artemis.UI.Exceptions;
using Artemis.UI.Screens.Root;
using Artemis.UI.Shared;
using Artemis.UI.Shared.DataModelPicker;
using Artemis.UI.Shared.DryIoc;
using Artemis.UI.Shared.Services;
using Artemis.WebClient.Updating.DryIoc;
using Artemis.WebClient.Workshop.DryIoc;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Logging;
using Avalonia.Styling;
using DryIoc;
using ReactiveUI;
using ReactiveUI.Avalonia;
using ReactiveUI.Builder;
using Splat;
using Splat.DryIoc;
using Container = DryIoc.Container;

namespace Artemis.UI;

public static class ArtemisBootstrapper
{
    private static Container? _container;
    private static Application? _application;

    public static IContainer Bootstrap(Application application, Action<IContainer>? configureServices = null)
    {
        if (_application != null || _container != null)
            throw new ArtemisUIException("UI already bootstrapped");

        Utilities.PrepareFirstLaunch();

        application.RequestedThemeVariant = ThemeVariant.Dark;
        _application = application;
        _container = new Container(rules => rules
            .WithMicrosoftDependencyInjectionRules()
            .WithConcreteTypeDynamicRegistrations()
            .WithoutThrowOnRegisteringDisposableTransient());

        _container.RegisterCore();
        _container.RegisterUI();
        _container.RegisterSharedUI();
        _container.RegisterUpdatingClient();
        _container.RegisterWorkshopClient();
        configureServices?.Invoke(_container);

        _container.UseDryIocDependencyResolver();

        // ReactiveUI registers its services into the locator once, when it is built. It is built here and not in
        // Program.cs so that its services end up in DryIoc's locator rather than in Splat's default one, which DryIoc
        // just replaced.
        if (Splat.Builder.AppBuilder.HasBeenBuilt)
            throw new ArtemisUIException("ReactiveUI was built before the container took over the service locator, don't call UseReactiveUI in Program.cs");
        AppLocator.CurrentMutable.CreateReactiveUIBuilder().WithAvalonia().WithExceptionHandler(RxExceptionHandler.Instance).BuildApp();

        Logger.Sink = _container.Resolve<SerilogAvaloniaSink>();
        return _container;
    }

    public static void Initialize()
    {
        if (_application == null || _container == null)
            throw new ArtemisUIException("UI not yet bootstrapped");
        if (_application.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            return;

        Constants.StartupArguments = new ReadOnlyCollection<string>(desktop.Args != null ? new List<string>(desktop.Args) : new List<string>());

        // Don't shut down when the last window closes, we might still be active in the tray
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        // Create the root view model that drives the UI
        RootViewModel rootViewModel = _container.Resolve<RootViewModel>();
        // Apply the root view model to the data context of the application so that tray icon commands work
        _application.DataContext = rootViewModel;

        RxExceptionHandler.Instance.Target = Observer.Create<Exception>(DisplayUnhandledException);
        DataModelPicker.DataModelUIService = _container.Resolve<IDataModelUIService>();
    }

    private static void DisplayUnhandledException(Exception exception)
    {
        _container?.Resolve<IWindowService>().ShowExceptionDialog("Exception", exception);
    }
}
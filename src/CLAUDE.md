# Artemis

Artemis is a desktop app that adds highly configurable RGB lighting support for games/peripherals (RGB.NET-based). Cross-platform via Avalonia, with OS-specific host projects for Windows/Linux/macOS.

## Solution layout

- `Artemis.Core` — domain/business logic: profiles, plugins, devices, services (DI-registered), color science, layouts. No UI dependency.
- `Artemis.Storage` — EF Core + SQLite persistence (`ArtemisDbContext`), entities and repositories. `Artemis.Storage.Legacy` handles migration from the old storage format.
- `Artemis.UI.Shared` — reusable MVVM building blocks shared by the main UI: routing framework (`Routing/`), `ActivatableViewModelBase`, shared controls/behaviors/converters/styles.
- `Artemis.UI` — the actual application screens (`Screens/...`), organized by feature area (ProfileEditor, Workshop, SurfaceEditor, Settings, etc.). This is where almost all feature work happens.
- `Artemis.UI.Windows` / `Artemis.UI.Linux` / `Artemis.UI.MacOS` — thin OS-specific host/entry-point projects (WinExe etc.) that reference `Artemis.UI`. On this machine, `Artemis.UI.Windows` is the one that actually runs.
- `Artemis.WebClient.Workshop` / `Artemis.WebClient.Updating` — GraphQL/HTTP clients for the workshop (plugin/profile marketplace) and update checks.
- Plugins themselves live in a separate sibling repo, `Artemis.Plugins` — not needed for typical work in this repo and not expected to be cloned alongside it.

Target framework: `net10.0` (Windows host uses `net10.0-windows10.0.17763.0`). Nullable reference types enabled everywhere.

## Build & verify

- Build the whole solution to sanity-check changes: `dotnet build Artemis.sln` (or `Artemis.UI.csproj` while iterating, but always do a full solution build before considering a task done).
- There is no automated test suite in this solution (no `*.Tests` projects) — verification is: it builds, plus running the app manually for anything UI-visible (see `run` skill / launch `Artemis.UI.Windows`).
- Treat compiler warnings you introduce as worth fixing, but the codebase already has a long tail of pre-existing warnings (obsolete API usage, missing XML docs, etc.) — don't try to clean those up incidentally.

## Hot reload

Most UI changes don't need a rebuild or a restart. Artemis' own XAML and plugins reload in different ways.

### Artemis UI (HotAvalonia)

Debug builds use [HotAvalonia](https://github.com/Kira-NT/HotAvalonia). `Directory.Build.targets` adds it to every non-test project and `Artemis.UI.Windows/App.axaml.cs` switches it on with `EnableHotReload()`. Release builds don't include it.

- The running Debug app watches the `.axaml` files in this source tree. Saving one reloads it in the app almost instantly (well under a second): views, user controls, windows, styles and resource dictionaries, in `Artemis.UI` and `Artemis.UI.Shared` alike.
- C# changes are not hot reloaded: view models, code-behind, converters, a new property a binding points at, a new `x:Name` or event handler used from code-behind. Those need a rebuild and a restart.
- A `StaticResource` is inlined when the XAML loads, so changing the resource doesn't update its uses until the file that uses it reloads too. While working on one, `{'StaticResource' Key}` (with the quotes) acts as a `DynamicResource` in Debug builds and as a normal `StaticResource` in Release.
- Setup a control does in its constructor doesn't run again on a reload. Put it in a parameterless instance method marked `[AvaloniaHotReload]` and it runs after every reload.

When you do need a restart: the Debug app runs from `Artemis.UI.Windows/bin/Artemis.UI.Windows.exe` and locks its files, so stop it first (`POST http://localhost:9696/remote/shutdown`), then build and start it again. All Artemis builds share one single-instance lock, so an installed Artemis has to be closed before a Debug build will start.

### Plugins

Artemis reloads plugins itself (`PluginManagementService.StartHotReload`), separately from HotAvalonia.

- It watches `Constants.PluginsFolder` (`%ProgramData%\Artemis-dev\Plugins` for Debug builds, `%ProgramData%\Artemis\Plugins` for Release) for a `plugin.json` being *created*. Overwriting an existing `plugin.json` or the DLLs triggers nothing.
- On a reload it disables and unloads the plugin, loads it again from its folder and re-enables it if it was enabled. Its features start fresh, so in-memory state is gone.
- Plugin assemblies are loaded into memory, so the files aren't locked and can be replaced while Artemis runs.
- Only plugins Artemis already loaded are reloaded; a new plugin folder needs a restart. Workshop-installed plugins live in the `workshop` folder, which isn't watched, so they are never hot reloaded.
- A plugin opts out with `"HotReloadSupported": false` in its `plugin.json`.
- Building a plugin with `EnablePluginCopy=true` (on by default when building in Visual Studio or Rider) copies it to `%ProgramData%\Artemis\Plugins`, the Release folder. For a Debug build of Artemis copy the build output to `%ProgramData%\Artemis-dev\Plugins\<plugin>` yourself, writing `plugin.json` last.

## MVVM conventions (ReactiveUI + DynamicData + Avalonia)

- View models use `PropertyChanged.SourceGenerator`: private backing fields annotated `[Notify]` (e.g. `[Notify] private ProfileConfiguration? _profileConfiguration;`) generate the public property — don't hand-write `INotifyPropertyChanged` boilerplate.
- Routable screens derive from `RoutableScreen` / `RoutableScreen<TParam>` (in `Artemis.UI.Shared.Routing`), which itself derives from `ActivatableViewModelBase`. Override `OnNavigating`/`OnClosing` for route lifecycle, not the constructor, for anything that depends on navigation parameters.
- The router (`Artemis.UI.Shared/Routing/Router/Router.cs`) recycles screen instances by default (`RecycleScreens = true`): navigating between two routes that resolve to the same view model type reuses the existing instance rather than constructing a new one. Don't assume a fresh instance per navigation — state must be reset/updated in `OnNavigating`, not just the constructor.
- Any `Transform`/`Bind`/subscription wiring on observable collections (DynamicData) or services goes inside `this.WhenActivated(d => { ... }).DisposeWith(d)`, even when the source is just one of the view model's own properties. This is the established convention throughout the codebase (see `ConfigurationSectionDesignViewModel`, `StatusBarViewModel`, `PropertiesViewModel`) — follow it for consistency and so activation/deactivation cleanup is automatic if the subscription later grows an external dependency.
- To react to a *changing* collection-valued property (e.g. rebinding a child list when the parent object changes), use `this.WhenAnyValue(vm => vm.Parent).Select(p => p?.Children.ToObservableChangeSet() ?? Observable.Empty<IChangeSet<T>>()).Switch()`. DynamicData's `Switch()` on an `IObservable<IObservable<IChangeSet<T>>>` clears the previously-bound results when the source switches — don't manually clear a `SourceList` in navigation code as a substitute for this.
- Prefer `SourceList<T>`/`SourceCache<T>` + `Connect()`/`ToObservableChangeSet()` + `.Transform(...).Bind(out ReadOnlyObservableCollection<TViewModel> x)` over manually maintaining `ObservableCollection<TViewModel>` in view models that wrap a model-level collection.
- DI is DryIoc (`Splat.DryIoc`); constructor injection throughout, view models are resolved via the container/`Func<TModel, TViewModel>` factories for per-item view model creation in `Transform`.

## Git

- Current default branch: `master`. Commit message style seen in history is short and imperative, often prefixed with the feature area, e.g. `Workshop - Fix misalignment in EntryTypes causing plugins to not load`, `Surface editor - Show model instead of device name`. Follow that `Area - Change` style when the change is scoped to one area; a plain imperative summary is fine otherwise.

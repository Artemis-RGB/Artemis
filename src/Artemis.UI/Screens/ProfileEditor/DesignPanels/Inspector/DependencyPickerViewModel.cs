using System;
using System.Collections.Generic;
using System.Linq;
using Artemis.Core;
using Artemis.UI.Shared;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Inspector;

/// <summary>
///     Picks the setting a setting or section depends on, and the value it needs to apply.
/// </summary>
public class DependencyPickerViewModel : ViewModelBase
{
    private readonly Func<Guid?> _getId;
    private readonly Func<string?> _getValue;
    private readonly Action<Guid?, string?> _set;

    public DependencyPickerViewModel(IEnumerable<ConfigurationInputItem> candidates, Func<Guid?> getId, Func<string?> getValue, Action<Guid?, string?> set, string hint)
    {
        _getId = getId;
        _getValue = getValue;
        _set = set;
        Hint = hint;

        // Any setting with choices, a toggle or a dropdown, can switch things on and off
        Options =
        [
            new DependencyOptionViewModel("Nothing, it always applies", null),
            ..candidates.Where(i => i.GetChoices().Count > 0).Select(i => new DependencyOptionViewModel(i.Name, i))
        ];
    }

    /// <summary>
    ///     Gets the settings that can be depended on, the first option makes it always apply.
    /// </summary>
    public IReadOnlyList<DependencyOptionViewModel> Options { get; }

    /// <summary>
    ///     Gets the explanation of what users see while it doesn't apply.
    /// </summary>
    public string Hint { get; }

    public DependencyOptionViewModel? SelectedOption
    {
        get => Options.FirstOrDefault(o => o.Item?.Id == _getId()) ?? Options[0];
        set
        {
            if (value == null || value.Item?.Id == _getId())
                return;

            _set(value.Item?.Id, value.Item?.GetChoices()[0].Value);
            this.RaisePropertyChanged();
            this.RaisePropertyChanged(nameof(Choices));
            this.RaisePropertyChanged(nameof(SelectedChoice));
            this.RaisePropertyChanged(nameof(HasDependency));
        }
    }

    public bool HasDependency => SelectedOption?.Item != null;

    /// <summary>
    ///     Gets the choices of the setting that is depended on.
    /// </summary>
    public IReadOnlyList<DependencyChoiceViewModel> Choices => SelectedOption?.Item?.GetChoices().Select(c => new DependencyChoiceViewModel(c.Name, c.Value)).ToList() ?? [];

    public DependencyChoiceViewModel? SelectedChoice
    {
        get => Choices.FirstOrDefault(c => c.Value == _getValue());
        set
        {
            if (value == null)
                return;

            _set(_getId(), value.Value);
            this.RaisePropertyChanged();
        }
    }
}

/// <summary>
///     A setting something can depend on, or none.
/// </summary>
public record DependencyOptionViewModel(string Name, ConfigurationInputItem? Item);

/// <summary>
///     A choice of the setting something depends on.
/// </summary>
public record DependencyChoiceViewModel(string Name, string? Value);

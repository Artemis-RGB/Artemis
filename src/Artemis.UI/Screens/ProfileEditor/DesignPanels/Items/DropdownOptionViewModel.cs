using System;
using Artemis.Core;
using Artemis.UI.Shared;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Items;

/// <summary>
///     One option of a dropdown setting while it is being designed.
/// </summary>
public class DropdownOptionViewModel : ViewModelBase
{
    private readonly Func<bool> _isDefault;
    private readonly Action _makeDefault;
    private readonly Action _remove;

    public DropdownOptionViewModel(ConfigurationDropdownValue option, bool isNumeric, Func<bool> isDefault, Action makeDefault, Action remove)
    {
        Option = option;
        IsNumeric = isNumeric;
        _isDefault = isDefault;
        _makeDefault = makeDefault;
        _remove = remove;
    }

    public ConfigurationDropdownValue Option { get; }
    public bool IsNumeric { get; }

    /// <summary>
    ///     Gets or sets a value indicating whether this option is the default; options are made the default, never un-made.
    /// </summary>
    public bool IsDefault
    {
        get => _isDefault();
        set
        {
            if (value)
                _makeDefault();
        }
    }

    public void Remove()
    {
        _remove();
    }

    public void Refresh()
    {
        this.RaisePropertyChanged(nameof(IsDefault));
    }
}

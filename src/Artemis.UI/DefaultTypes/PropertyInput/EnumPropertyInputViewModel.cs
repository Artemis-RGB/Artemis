using System;
using Artemis.Core;
using Artemis.UI.Shared.Services.ProfileEditor;
using Artemis.UI.Shared.Services.PropertyInput;
using ReactiveUI;

namespace Artemis.UI.DefaultTypes.PropertyInput;

public class EnumPropertyInputViewModel<T> : PropertyInputViewModel<T>, IEnumPropertyInputViewModel where T : Enum
{
    public EnumPropertyInputViewModel(LayerProperty<T> layerProperty, IProfileEditorService profileEditorService, IPropertyInputService propertyInputService)
        : base(layerProperty, profileEditorService, propertyInputService)
    {
        // TODO: Test if WhenActivated works here
        this.WhenAnyValue(vm => vm.InputValue).Subscribe(_ => this.RaisePropertyChanged(nameof(EnumInputValue)));
    }

    public Type EnumType => typeof(T);

    public object? EnumInputValue
    {
        get => InputValue;
        set
        {
            if (value is T enumValue)
                InputValue = enumValue;
        }
    }
}
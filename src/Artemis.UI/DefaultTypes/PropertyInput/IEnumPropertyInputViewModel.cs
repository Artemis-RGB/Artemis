namespace Artemis.UI.DefaultTypes.PropertyInput;

/// <summary>
///     Gives compiled bindings non-generic access to the value of an <see cref="EnumPropertyInputViewModel{T}" />.
/// </summary>
public interface IEnumPropertyInputViewModel
{
    object? EnumInputValue { get; set; }
}

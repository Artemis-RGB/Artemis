using System.Text.Json.Serialization;

namespace Artemis.Storage.Entities.Profile.AdaptionHints;

[JsonDerivedType(typeof(CategoryAdaptionHintEntity), "Category")]
[JsonDerivedType(typeof(DeviceAdaptionHintEntity), "Device")]
[JsonDerivedType(typeof(KeyboardSectionAdaptionHintEntity), "KeyboardSection")]
[JsonDerivedType(typeof(SingleLedAdaptionHintEntity), "SingleLed")]
[JsonDerivedType(typeof(LedsAdaptionHintEntity), "Leds")]
public interface IAdaptionHintEntity;
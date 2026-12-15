using System;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;

namespace Artemis.Core;

/// <summary>
///     Reads the Artemis-specific custom data of XML layouts, which RGB.NET hands over as the raw <c>CustomData</c> element
/// </summary>
internal static class LayoutCustomDataReader
{
    private static readonly XmlSerializer DeviceDataSerializer = new(typeof(LayoutCustomDeviceData));
    private static readonly XmlSerializer LedDataSerializer = new(typeof(LayoutCustomLedData));

    public static LayoutCustomDeviceData ReadDeviceData(object? customData)
    {
        return Read<LayoutCustomDeviceData>(DeviceDataSerializer, customData) ?? new LayoutCustomDeviceData();
    }

    public static LayoutCustomLedData ReadLedData(object? customData)
    {
        return Read<LayoutCustomLedData>(LedDataSerializer, customData) ?? new LayoutCustomLedData();
    }

    private static T? Read<T>(XmlSerializer serializer, object? customData) where T : class
    {
        // JSON layouts carry their custom data as a JsonElement, Artemis doesn't put anything there
        if (customData is not XElement element)
            return null;

        try
        {
            using XmlReader reader = element.CreateReader();
            return serializer.Deserialize(reader) as T;
        }
        catch (InvalidOperationException)
        {
            // Custom data that doesn't match the expected structure is ignored, the layout itself stays usable
            return null;
        }
    }
}

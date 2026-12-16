using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Artemis.Storage.Entities.Profile;
using RGB.NET.Core;

namespace Artemis.Core.Services;

/// <summary>
///     Hides the device identifiers of exported profiles. RGB.NET device IDs contain serial numbers, MAC addresses and
///     device paths, an exported profile only gets the provider and a keyed hash of the rest. The key belongs to this
///     installation, so importing on the same installation finds the devices again and nobody else can tell which device
///     a hash belongs to.
/// </summary>
internal static class ExportedDeviceIdentifiers
{
    private const char HASH_PREFIX = '#';
    private const int HASH_BYTES = 8;

    /// <summary>
    ///     Returns the identifier to export for the provided device identifier. Identifiers that aren't RGB.NET device IDs,
    ///     such as the legacy ones made of the device name, manufacturer, model and type, are exported as they are.
    /// </summary>
    public static string Hash(string identifier, byte[] key)
    {
        if (!DeviceId.TryParse(identifier, out DeviceId deviceId) || IsHash(deviceId))
            return identifier;

        byte[] hash = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(deviceId.HardwareKey));
        return new DeviceId(deviceId.Provider, HASH_PREFIX + Convert.ToHexStringLower(hash, 0, HASH_BYTES)).ToString();
    }

    /// <summary>
    ///     Replaces the device identifiers of every LED in the profile by the ones to export.
    /// </summary>
    public static void HashLeds(ProfileEntity profile, byte[] key)
    {
        foreach (LedEntity led in profile.Layers.SelectMany(l => l.Leds))
            led.DeviceIdentifier = Hash(led.DeviceIdentifier, key);
    }

    /// <summary>
    ///     Replaces the hashed device identifiers of the LEDs in an imported profile by the identifiers of the known devices
    ///     they belong to. Hashes of devices this installation doesn't know, or made by another installation, stay as they are.
    /// </summary>
    public static void RestoreLeds(ProfileEntity profile, byte[] key, IEnumerable<string> knownIdentifiers)
    {
        Dictionary<string, string> identifiers = new();
        foreach (string identifier in knownIdentifiers)
        {
            string hash = Hash(identifier, key);
            if (hash != identifier)
                identifiers.TryAdd(hash, identifier);
        }

        foreach (LedEntity led in profile.Layers.SelectMany(l => l.Leds))
        {
            if (identifiers.TryGetValue(led.DeviceIdentifier, out string? identifier))
                led.DeviceIdentifier = identifier;
        }
    }

    private static bool IsHash(DeviceId deviceId)
    {
        string hardwareKey = deviceId.HardwareKey;
        return hardwareKey.Length == 1 + HASH_BYTES * 2 && hardwareKey[0] == HASH_PREFIX && !hardwareKey.AsSpan(1).ContainsAnyExcept("0123456789abcdef");
    }
}

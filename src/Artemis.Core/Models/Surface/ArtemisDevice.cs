using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using Artemis.Core.DeviceProviders;
using Artemis.Core.Providers;
using Artemis.Core.Services;
using Artemis.Storage.Entities.Surface;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.Core;

/// <summary>
///     Represents an RGB device usable by Artemis, provided by a <see cref="DeviceProviders.DeviceProvider" />
/// </summary>
public class ArtemisDevice : CorePropertyChanged
{
    private List<OriginalLed> _originalLeds;
    private Size _originalSize;
    private string _computedLegacyIdentifier;
    private SKPath? _path;
    private long _renderedFrames;
    private SKRect _rectangle;

    internal ArtemisDevice(IRGBDevice rgbDevice, DeviceProvider deviceProvider)
    {
        _originalLeds = new List<OriginalLed>(rgbDevice.Leds.Select(l => new OriginalLed(l)));
        _originalSize = rgbDevice.Size;

        RgbDevice = rgbDevice;
        Identifier = rgbDevice.Id.ToString();
        _computedLegacyIdentifier = rgbDevice.GetLegacyDeviceIdentifier();
        State = GetState(rgbDevice.ConnectionState);
        DeviceEntity = new DeviceEntity();
        DeviceProvider = deviceProvider;
        UpdateLastSeen();

        DeviceEntity.Rotation = 0;
        DeviceEntity.Scale = 1;
        ZIndex = 1;
        RedScale = 1;
        GreenScale = 1;
        BlueScale = 1;
        IsEnabled = true;

        LedIds = new ReadOnlyDictionary<LedId, ArtemisLed>(new Dictionary<LedId, ArtemisLed>());
        Leds = new ReadOnlyCollection<ArtemisLed>(new List<ArtemisLed>());
        InputIdentifiers = [];
        InputMappings = new Dictionary<ArtemisLed, ArtemisLed>();
        Categories = [];
        LayoutSelection = new LayoutSelection {Type = DefaultLayoutProvider.LAYOUT_TYPE};

        RgbDevice.ColorCorrections.Clear();
        RgbDevice.ColorCorrections.Add(new ScaleColorCorrection(this));

        CreateArtemisLeds(false);
        ApplyKeyboardLayout();
        ApplyPlacement();
        Save();
    }

    internal ArtemisDevice(IRGBDevice rgbDevice, DeviceProvider deviceProvider, DeviceEntity deviceEntity)
    {
        _originalLeds = new List<OriginalLed>(rgbDevice.Leds.Select(l => new OriginalLed(l)));
        _originalSize = rgbDevice.Size;

        RgbDevice = rgbDevice;
        Identifier = rgbDevice.Id.ToString();
        _computedLegacyIdentifier = rgbDevice.GetLegacyDeviceIdentifier();
        State = GetState(rgbDevice.ConnectionState);
        DeviceEntity = deviceEntity;
        DeviceProvider = deviceProvider;
        UpdateLastSeen();

        LedIds = new ReadOnlyDictionary<LedId, ArtemisLed>(new Dictionary<LedId, ArtemisLed>());
        Leds = new ReadOnlyCollection<ArtemisLed>(new List<ArtemisLed>());
        InputIdentifiers = [];
        InputMappings = new Dictionary<ArtemisLed, ArtemisLed>();
        Categories = [];
        LayoutSelection = new LayoutSelection {Type = DefaultLayoutProvider.LAYOUT_TYPE};

        foreach (DeviceInputIdentifierEntity identifierEntity in DeviceEntity.InputIdentifiers)
            InputIdentifiers.Add(new ArtemisDeviceInputIdentifier(identifierEntity.InputProvider, identifierEntity.Identifier));

        RgbDevice.ColorCorrections.Clear();
        RgbDevice.ColorCorrections.Add(new ScaleColorCorrection(this));

        CreateArtemisLeds(false);
        Load();
        ApplyKeyboardLayout();
        ApplyPlacement();
    }

    /// <summary>
    ///     Gets the ID of this device: its RGB.NET device id, made of the provider name and a hardware key such as a serial
    ///     number
    /// </summary>
    public string Identifier { get; }

    /// <summary>
    ///     Gets the ID Artemis used for this device before RGB.NET 4, made of its name, manufacturer, model and type. Profiles
    ///     made back then refer to the device by it, so layers find their LEDs by either ID
    /// </summary>
    public string LegacyIdentifier => DeviceEntity.LegacyId ?? _computedLegacyIdentifier;

    /// <summary>
    ///     Gets the rectangle covering the device
    /// </summary>
    public SKRect Rectangle
    {
        get => _rectangle;
        private set => SetAndNotify(ref _rectangle, value);
    }

    /// <summary>
    ///     Gets the path surrounding the device
    /// </summary>
    public SKPath? Path
    {
        get => _path;
        private set => SetAndNotify(ref _path, value);
    }

    /// <summary>
    ///     Gets the RGB.NET device backing this Artemis device
    /// </summary>
    public IRGBDevice RgbDevice { get; private set; }

    /// <summary>
    ///     Gets the device type of the ArtemisDevice
    /// </summary>
    public RGBDeviceType DeviceType => RgbDevice.DeviceInfo.DeviceType;

    /// <summary>
    ///     Gets the device provider that provided this device
    /// </summary>
    public DeviceProvider DeviceProvider { get; }

    /// <summary>
    ///     Gets a read only collection containing the LEDs of this device
    /// </summary>
    public ReadOnlyCollection<ArtemisLed> Leds { get; private set; }

    /// <summary>
    ///     Gets the number of frames that gave the LEDs of this device a new <see cref="ArtemisLed.RenderedColor" />. Compare it
    ///     with an earlier value to find out whether anything was rendered since, for example to redraw a preview.
    /// </summary>
    public long RenderedFrames => Interlocked.Read(ref _renderedFrames);

    /// <summary>
    ///     Gets a dictionary containing all the LEDs of this device with their corresponding RGB.NET <see cref="LedId" /> as
    ///     key
    /// </summary>
    public ReadOnlyDictionary<LedId, ArtemisLed> LedIds { get; private set; }

    /// <summary>
    ///     Gets a list of input identifiers associated with this device
    /// </summary>
    public List<ArtemisDeviceInputIdentifier> InputIdentifiers { get; }

    /// <summary>
    ///     Gets a list of input mappings configured on the device
    /// </summary>
    public Dictionary<ArtemisLed, ArtemisLed> InputMappings { get; }

    /// <summary>
    ///     Gets a list containing the categories of this device
    /// </summary>
    public HashSet<DeviceCategory> Categories { get; }

    /// <summary>
    ///     Gets the layout selection applied to this device
    /// </summary>
    public LayoutSelection LayoutSelection { get; }

    /// <summary>
    ///     Gets or sets the X-position of the device
    /// </summary>
    public float X
    {
        get => DeviceEntity.X;
        set
        {
            DeviceEntity.X = value;
            RgbDevice.Location = new Point(DeviceEntity.X, DeviceEntity.Y);
            CalculateRenderProperties();
            OnPropertyChanged(nameof(X));
        }
    }

    /// <summary>
    ///     Gets or sets the Y-position of the device
    /// </summary>
    public float Y
    {
        get => DeviceEntity.Y;
        set
        {
            DeviceEntity.Y = value;
            RgbDevice.Location = new Point(DeviceEntity.X, DeviceEntity.Y);
            CalculateRenderProperties();
            OnPropertyChanged(nameof(Y));
        }
    }

    /// <summary>
    ///     Gets or sets the rotation of the device
    /// </summary>
    public float Rotation
    {
        get => DeviceEntity.Rotation;
        set
        {
            DeviceEntity.Rotation = value;
            RgbDevice.Rotation = DeviceEntity.Rotation;
            CalculateRenderProperties();
            OnPropertyChanged(nameof(Rotation));
        }
    }

    /// <summary>
    ///     Gets or sets the scale of the device
    /// </summary>
    public float Scale
    {
        get => DeviceEntity.Scale;
        set
        {
            DeviceEntity.Scale = value;
            RgbDevice.Scale = DeviceEntity.Scale;
            CalculateRenderProperties();
            OnPropertyChanged(nameof(Scale));
        }
    }

    /// <summary>
    ///     Gets or sets the Z-index of the device
    /// </summary>
    public int ZIndex
    {
        get => DeviceEntity.ZIndex;
        set
        {
            DeviceEntity.ZIndex = value;
            OnPropertyChanged(nameof(ZIndex));
        }
    }

    /// <summary>
    ///     Gets or sets the scale of the red color component used for calibration
    /// </summary>
    public float RedScale
    {
        get => DeviceEntity.RedScale;
        set
        {
            DeviceEntity.RedScale = value;
            OnPropertyChanged(nameof(RedScale));
        }
    }

    /// <summary>
    ///     Gets or sets the scale of the green color component used for calibration
    /// </summary>
    public float GreenScale
    {
        get => DeviceEntity.GreenScale;
        set
        {
            DeviceEntity.GreenScale = value;
            OnPropertyChanged(nameof(GreenScale));
        }
    }

    /// <summary>
    ///     Gets or sets the scale of the blue color component used for calibration
    /// </summary>
    public float BlueScale
    {
        get => DeviceEntity.BlueScale;
        set
        {
            DeviceEntity.BlueScale = value;
            OnPropertyChanged(nameof(BlueScale));
        }
    }

    /// <summary>
    ///     Gets a boolean indicating whether this devices is enabled or not
    ///     <para>Note: To enable/disable a device use the methods provided by <see cref="IDeviceService" /></para>
    /// </summary>
    public bool IsEnabled
    {
        get => DeviceEntity.IsEnabled;
        internal set
        {
            DeviceEntity.IsEnabled = value;
            OnPropertyChanged(nameof(IsEnabled));
        }
    }

    /// <summary>
    ///     Gets whether the device can currently be written to. A device that isn't connected keeps its place on the surface
    ///     and in profiles.
    ///     <para>Note: Changes on the thread of the device service, see <see cref="IDeviceService" /></para>
    /// </summary>
    public ArtemisDeviceState State { get; private set; }

    /// <summary>
    ///     Gets the reason of the last change of <see cref="State" />, <see langword="null" /> if it didn't change since the
    ///     device was added
    /// </summary>
    public ConnectionChangeReason? StateReason { get; private set; }

    /// <summary>
    ///     Gets the exception that caused the last change of <see cref="State" />, if any
    /// </summary>
    public Exception? StateException { get; private set; }

    /// <summary>
    ///     Gets or sets the physical layout of the device e.g. ISO or ANSI.
    ///     <para>Only applicable to keyboards</para>
    /// </summary>
    public KeyboardLayoutType PhysicalLayout
    {
        get => (KeyboardLayoutType) DeviceEntity.PhysicalLayout;
        set
        {
            DeviceEntity.PhysicalLayout = (int) value;
            OnPropertyChanged(nameof(PhysicalLayout));
        }
    }

    /// <summary>
    ///     Gets a boolean indicating whether the <see cref="PhysicalLayout" /> of this keyboard was detected when the device was
    ///     last set up, see <see cref="DeviceProvider.GetPhysicalLayout" />. If not, the user selects it.
    ///     <para>Always <see langword="false" /> for devices that aren't keyboards</para>
    /// </summary>
    public bool IsPhysicalLayoutDetected
    {
        get;
        private set
        {
            if (field == value)
                return;

            field = value;
            OnPropertyChanged(nameof(IsPhysicalLayoutDetected));
        }
    }

    /// <summary>
    ///     Gets or sets the logical layout of the device e.g. DE, UK or US.
    ///     <para>Only applicable to keyboards</para>
    /// </summary>
    public string? LogicalLayout
    {
        get => DeviceEntity.LogicalLayout;
        set
        {
            DeviceEntity.LogicalLayout = value;
            OnPropertyChanged(nameof(LogicalLayout));
        }
    }

    /// <summary>
    ///     Gets a boolean indicating whether the <see cref="LogicalLayout" /> of this keyboard was detected when the device was
    ///     last set up, see <see cref="DeviceProvider.GetLogicalLayout" />. If not, the user selects it.
    ///     <para>Always <see langword="false" /> for devices that aren't keyboards</para>
    /// </summary>
    public bool IsLogicalLayoutDetected
    {
        get;
        private set
        {
            if (field == value)
                return;

            field = value;
            OnPropertyChanged(nameof(IsLogicalLayoutDetected));
        }
    }

    /// <summary>
    ///     Gets the layout of the device expanded with Artemis-specific data
    /// </summary>
    public ArtemisLayout? Layout { get; internal set; }

    internal DeviceEntity DeviceEntity { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return $"[{RgbDevice.DeviceInfo.DeviceType}] {RgbDevice.DeviceInfo.DeviceName} - {X}.{Y}.{ZIndex}";
    }

    /// <summary>
    ///     Attempts to retrieve the <see cref="ArtemisLed" /> that corresponds the provided RGB.NET <see cref="Led" />
    /// </summary>
    /// <param name="led">The RGB.NET <see cref="Led" /> to find the corresponding <see cref="ArtemisLed" /> for </param>
    /// <param name="applyInputMapping">
    ///     If <see langword="true" />, LEDs mapped to different LEDs <see cref="InputMappings" />
    ///     are taken into consideration
    /// </param>
    /// <returns>If found, the corresponding <see cref="ArtemisLed" />; otherwise <see langword="null" />.</returns>
    public ArtemisLed? GetLed(Led led, bool applyInputMapping)
    {
        return GetLed(led.Id, applyInputMapping);
    }

    /// <summary>
    ///     Attempts to retrieve the <see cref="ArtemisLed" /> that corresponds the provided RGB.NET <see cref="LedId" />
    /// </summary>
    /// <param name="ledId">The RGB.NET <see cref="LedId" /> to find the corresponding <see cref="ArtemisLed" /> for </param>
    /// <param name="applyInputMapping">
    ///     If <see langword="true" />, LEDs mapped to different LEDs <see cref="InputMappings" />
    ///     are taken into consideration
    /// </param>
    /// <returns>If found, the corresponding <see cref="ArtemisLed" />; otherwise <see langword="null" />.</returns>
    public ArtemisLed? GetLed(LedId ledId, bool applyInputMapping)
    {
        LedIds.TryGetValue(ledId, out ArtemisLed? artemisLed);
        if (artemisLed == null)
            return null;

        if (applyInputMapping && InputMappings.TryGetValue(artemisLed, out ArtemisLed? mappedLed))
            return mappedLed;
        return artemisLed;
    }

    /// <summary>
    ///     Occurs when the underlying RGB.NET device was updated
    /// </summary>
    public event EventHandler? DeviceUpdated;

    /// <summary>
    ///     Occurs when the device provider replaced the RGB.NET device with a new one, for example because the device came
    ///     back with different LEDs. <see cref="RgbDevice" />, <see cref="Leds" /> and the layout are new, everything else is
    ///     kept.
    ///     <para>Note: Raised on the thread of the device service, see <see cref="IDeviceService" /></para>
    /// </summary>
    public event EventHandler? RgbDeviceChanged;

    /// <summary>
    ///     Applies the default categories for this device to the <see cref="Categories" /> list
    /// </summary>
    public void ApplyDefaultCategories()
    {
        switch (RgbDevice.DeviceInfo.DeviceType)
        {
            case RGBDeviceType.Keyboard:
            case RGBDeviceType.Mouse:
            case RGBDeviceType.Headset:
            case RGBDeviceType.Mousepad:
            case RGBDeviceType.HeadsetStand:
            case RGBDeviceType.Keypad:
                Categories.Add(DeviceCategory.Peripherals);
                break;
            case RGBDeviceType.Mainboard:
            case RGBDeviceType.GraphicsCard:
            case RGBDeviceType.DRAM:
            case RGBDeviceType.Fan:
            case RGBDeviceType.LedStripe:
            case RGBDeviceType.Cooler:
                Categories.Add(DeviceCategory.Case);
                break;
            case RGBDeviceType.Speaker:
                Categories.Add(DeviceCategory.Desk);
                break;
            case RGBDeviceType.Monitor:
                Categories.Add(DeviceCategory.Monitor);
                break;
            case RGBDeviceType.LedMatrix:
                Categories.Add(DeviceCategory.Room);
                break;
        }
    }

    /// <summary>
    ///     Applies the provided layout to the device
    /// </summary>
    /// <param name="layout">The layout to apply</param>
    /// <param name="createMissingLeds">
    ///     A boolean indicating whether to add missing LEDs defined in the layout but missing on
    ///     the device
    /// </param>
    /// <param name="removeExcessiveLeds">
    ///     A boolean indicating whether to remove excess LEDs present in the device but missing
    ///     in the layout
    /// </param>
    public void ApplyLayout(ArtemisLayout? layout, bool createMissingLeds, bool removeExcessiveLeds)
    {
        if (layout != null && layout.IsValid && createMissingLeds && !DeviceProvider.CreateMissingLedsSupported)
            throw new ArtemisCoreException($"Cannot apply layout with {nameof(createMissingLeds)} set to true because the device provider does not support it");
        if (layout != null && layout.IsValid && removeExcessiveLeds && !DeviceProvider.RemoveExcessiveLedsSupported)
            throw new ArtemisCoreException($"Cannot apply layout with {nameof(removeExcessiveLeds)} set to true because the device provider does not support it");

        if (layout != null && !layout.IsValid)
            layout = null;
        layout?.ResolveVariant(PhysicalLayout);

        // The LEDs as the device provider created them and the layout on top, in one configuration: renderers see the old or the
        // new LEDs, never a mix, and LEDs both have are moved instead of recreated
        RgbDevice.ConfigureLeds(builder =>
        {
            HashSet<LedId> originalLedIds = [];
            foreach (OriginalLed originalLed in _originalLeds)
            {
                originalLedIds.Add(originalLed.Id);
                Led led = builder[originalLed.Id] ?? builder.Add(originalLed.Id, originalLed.Location, originalLed.Size);
                builder.Place(led, originalLed.Location, originalLed.Size, originalLed.Shape, originalLed.ShapeData);
                builder.SetMetadata(led, null);
            }

            builder.SetDeviceSize(_originalSize);
            builder.SetMetadata(null);

            HashSet<LedId> createdLeds = builder.Leds.Select(l => l.Id).Where(id => !originalLedIds.Contains(id)).ToHashSet();
            if (layout != null)
                layout.ApplyTo(builder, createMissingLeds, removeExcessiveLeds, createdLeds);
            else
                foreach (LedId ledId in createdLeds)
                    builder.Remove(ledId);
        });
        Layout = layout;

        // Recreate Artemis LEDs
        CreateArtemisLeds(true);
        // Calculate render properties with the new layout
        CalculateRenderProperties();
    }

    internal void OnColorsRendered()
    {
        Interlocked.Increment(ref _renderedFrames);
    }

    /// <summary>
    ///     Takes over a new RGB.NET device of the same device: the device provider replaced the old one. Afterwards the device
    ///     has its color correction, LEDs, input mappings and placement again, its layout has to be loaded again.
    /// </summary>
    internal void Rebind(IRGBDevice rgbDevice)
    {
        // The LEDs and their input mappings are recreated from the entity, keep what changed since it was last saved
        Save();

        RgbDevice = rgbDevice;
        _computedLegacyIdentifier = rgbDevice.GetLegacyDeviceIdentifier();
        _originalLeds = new List<OriginalLed>(rgbDevice.Leds.Select(l => new OriginalLed(l)));
        _originalSize = rgbDevice.Size;
        Layout = null;
        UpdateLastSeen();

        RgbDevice.ColorCorrections.Clear();
        RgbDevice.ColorCorrections.Add(new ScaleColorCorrection(this));

        CreateArtemisLeds(true);
        ApplyKeyboardLayout();
        ApplyPlacement();
        OnPropertyChanged(nameof(RgbDevice));
    }

    /// <summary>
    ///     Invokes the <see cref="RgbDeviceChanged" /> event
    /// </summary>
    internal void OnRgbDeviceChanged()
    {
        RgbDeviceChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    ///     Invokes the <see cref="DeviceUpdated" /> event
    /// </summary>
    protected virtual void OnDeviceUpdated()
    {
        DeviceUpdated?.Invoke(this, EventArgs.Empty);
    }

    // Keeps what's needed to show the device while it's not connected
    private void UpdateLastSeen()
    {
        IRGBDeviceInfo deviceInfo = RgbDevice.DeviceInfo;
        DeviceEntity.Name = deviceInfo.DeviceName;
        DeviceEntity.Manufacturer = deviceInfo.Manufacturer;
        DeviceEntity.Model = deviceInfo.Model;
        DeviceEntity.DeviceType = (int) deviceInfo.DeviceType;
        DeviceEntity.LastSeen = DateTimeOffset.UtcNow;
    }

    internal void Save()
    {
        // Other properties are computed
        DeviceEntity.Id = Identifier;
        DeviceEntity.IdKind = DeviceIdKind.DeviceId;
        DeviceEntity.DeviceProvider = DeviceProvider.Plugin.Guid.ToString();

        DeviceEntity.InputIdentifiers.Clear();
        foreach (ArtemisDeviceInputIdentifier identifier in InputIdentifiers)
            DeviceEntity.InputIdentifiers.Add(new DeviceInputIdentifierEntity {InputProvider = identifier.InputProvider, Identifier = identifier.Identifier});

        DeviceEntity.InputMappings.Clear();
        foreach ((ArtemisLed? original, ArtemisLed? mapped) in InputMappings)
            DeviceEntity.InputMappings.Add(new InputMappingEntity {OriginalLedId = (int) original.RgbLed.Id, MappedLedId = (int) mapped.RgbLed.Id});

        DeviceEntity.Categories.Clear();
        foreach (DeviceCategory deviceCategory in Categories)
            DeviceEntity.Categories.Add((int) deviceCategory);

        DeviceEntity.LayoutType = LayoutSelection.Type;
        DeviceEntity.LayoutParameter = LayoutSelection.Parameter;
    }

    internal void Load()
    {
        InputIdentifiers.Clear();
        foreach (DeviceInputIdentifierEntity identifierEntity in DeviceEntity.InputIdentifiers)
            InputIdentifiers.Add(new ArtemisDeviceInputIdentifier(identifierEntity.InputProvider, identifierEntity.Identifier));

        Categories.Clear();
        foreach (int deviceEntityCategory in DeviceEntity.Categories)
            Categories.Add((DeviceCategory) deviceEntityCategory);
        if (!Categories.Any())
            ApplyDefaultCategories();

        LayoutSelection.Type = DeviceEntity.LayoutType;
        LayoutSelection.Parameter = DeviceEntity.LayoutParameter;

        LoadInputMappings();
    }

    internal void CalculateRenderProperties()
    {
        Rectangle = RgbDevice.Boundary.ToSKRect();
        if (!Leds.Any())
            return;

        foreach (ArtemisLed led in Leds)
            led.CalculateRectangles();

        SKPath path = new() {FillType = SKPathFillType.Winding};
        foreach (ArtemisLed artemisLed in Leds)
            path.AddRect(artemisLed.AbsoluteRectangle);

        Path = path;

        OnDeviceUpdated();
    }

    private void CreateArtemisLeds(bool loadInputMappings)
    {
        Leds = RgbDevice.Leds.Select(l => new ArtemisLed(l, this)).ToList().AsReadOnly();
        LedIds = new ReadOnlyDictionary<LedId, ArtemisLed>(Leds.ToDictionary(l => l.RgbLed.Id, l => l));

        if (loadInputMappings)
            LoadInputMappings();
    }

    private void LoadInputMappings()
    {
        InputMappings.Clear();
        foreach (InputMappingEntity deviceEntityInputMapping in DeviceEntity.InputMappings)
        {
            ArtemisLed? original = Leds.FirstOrDefault(l => l.RgbLed.Id == (LedId) deviceEntityInputMapping.OriginalLedId);
            ArtemisLed? mapped = Leds.FirstOrDefault(l => l.RgbLed.Id == (LedId) deviceEntityInputMapping.MappedLedId);
            if (original != null && mapped != null)
                InputMappings.Add(original, mapped);
        }
    }

    private void ApplyKeyboardLayout()
    {
        if (RgbDevice.DeviceInfo.DeviceType != RGBDeviceType.Keyboard)
        {
            IsPhysicalLayoutDetected = false;
            IsLogicalLayoutDetected = false;
            return;
        }

        // The plugin or else RGB.NET tells the layouts, a device neither can tell them for keeps the ones it had
        KeyboardLayoutType physicalLayout = DeviceProvider.GetPhysicalLayout(RgbDevice);
        IsPhysicalLayoutDetected = physicalLayout != KeyboardLayoutType.Unknown;
        PhysicalLayout = IsPhysicalLayoutDetected ? physicalLayout : (KeyboardLayoutType) DeviceEntity.PhysicalLayout;

        string? logicalLayout = DeviceProvider.GetLogicalLayout(RgbDevice);
        IsLogicalLayoutDetected = logicalLayout != null;
        LogicalLayout = logicalLayout ?? DeviceEntity.LogicalLayout;
    }

    /// <summary>
    ///     Changes the state, returns the state it was in before or <see langword="null" /> if it didn't change
    /// </summary>
    internal ArtemisDeviceState? SetState(ArtemisDeviceState state, ConnectionChangeReason reason, Exception? exception)
    {
        ArtemisDeviceState oldState = State;
        if (oldState == state)
            return null;

        State = state;
        StateReason = reason;
        StateException = exception;
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(StateReason));
        OnPropertyChanged(nameof(StateException));
        return oldState;
    }

    internal static ArtemisDeviceState GetState(DeviceConnectionState connectionState)
    {
        return connectionState switch
        {
            DeviceConnectionState.Connected => ArtemisDeviceState.Connected,
            DeviceConnectionState.Disconnected => ArtemisDeviceState.Disconnected,
            DeviceConnectionState.Suspended => ArtemisDeviceState.Suspended,
            _ => ArtemisDeviceState.Offline
        };
    }

    // Applies the stored placement to the RGB.NET device. It doesn't need to be attached to a surface for that, so a device
    // is in place before it's attached and a disabled device is where it was stored
    private void ApplyPlacement()
    {
        RgbDevice.Rotation = DeviceEntity.Rotation;
        RgbDevice.Scale = DeviceEntity.Scale;
        RgbDevice.Location = new Point(DeviceEntity.X, DeviceEntity.Y);
        CalculateRenderProperties();
    }
}

/// <summary>
///     Represents a device category
/// </summary>
public enum DeviceCategory
{
    /// <summary>
    ///     A device used to light up (part of) the desk
    /// </summary>
    Desk,

    /// <summary>
    ///     A device attached or embedded into the monitor
    /// </summary>
    Monitor,

    /// <summary>
    ///     A device placed or embedded into the case
    /// </summary>
    Case,

    /// <summary>
    ///     A device used to light up (part of) the room
    /// </summary>
    Room,

    /// <summary>
    ///     A peripheral
    /// </summary>
    Peripherals
}
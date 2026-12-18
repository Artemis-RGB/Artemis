using Artemis.Core;

namespace Artemis.WebClient.Workshop.Handlers.UploadHandlers;

public class LayoutEntrySource : IEntrySource
{
    public LayoutEntrySource(ArtemisLayout layout)
    {
        Layout = layout;
    }

    public ArtemisLayout Layout { get; set; }
    public List<LayoutInfo> LayoutInfo { get; set; } = [];
    public Core.KeyboardLayoutType PhysicalLayout { get; set; }
}

public class LayoutInfo
{
    public string Vendor { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public Guid DeviceProviderId { get; set; }
}
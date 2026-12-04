namespace Artemis.Core.Tests.Infrastructure.VisualScripting;

/// <summary>
///     A node that outputs the value of one of the profile's settings, like the profile setting node in Artemis.Plugins.
///     It looks the setting up once, when the script loads.
/// </summary>
[Node("Test profile setting", "Outputs the value of one of the profile's settings", "Tests")]
public class TestProfileSettingNode : Node<Guid>
{
    public TestProfileSettingNode()
    {
        Output = CreateOutputPin(typeof(object), "Value");
    }

    public OutputPin Output { get; }

    /// <summary>
    ///     Gets the setting the node found when the script loaded
    /// </summary>
    public ConfigurationInputItem? Setting { get; private set; }

    public override void Initialize(INodeScript script)
    {
        ProfileConfiguration? profileConfiguration = script.Context as ProfileConfiguration ?? (script.Context as Profile)?.Configuration;
        Setting = profileConfiguration?.ConfigurationInputItems.FirstOrDefault(i => i.Id == Storage);
        if (Setting != null)
            Output.ChangeType(Setting.ValueType);
    }

    public override void Evaluate()
    {
        Output.Value = Setting?.BaseValue;
    }
}

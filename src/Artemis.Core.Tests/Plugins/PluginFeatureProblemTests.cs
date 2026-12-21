using Artemis.Core.Tests.Infrastructure.Plugins;

namespace Artemis.Core.Tests.Plugins;

public class PluginFeatureProblemTests : IDisposable
{
    private readonly TestPlugin _plugin = new();
    private readonly ProblemFeature _feature;
    private int _changes;

    public PluginFeatureProblemTests()
    {
        _feature = _plugin.RegisterFeature(new ProblemFeature());
        _feature.ReportedProblemChanged += (_, _) => _changes++;
        _plugin.Plugin.SetEnabled(true);
    }

    [Fact]
    public void ReportedProblems_StayUntilTheyAreCleared()
    {
        _feature.SetEnabled(true);

        _feature.Report("Proxy not running", "Start the proxy.");
        _feature.ReportedProblem.ShouldBe(new PluginFeatureProblem("Proxy not running", "Start the proxy."));
        _changes.ShouldBe(1);

        _feature.Clear();
        _feature.ReportedProblem.ShouldBeNull();
        _changes.ShouldBe(2);
    }

    [Fact]
    public void ReportingTheSameProblemAgain_DoesNotRaiseAChange()
    {
        _feature.SetEnabled(true);

        _feature.Report("Proxy not running", "Start the proxy.");
        _feature.Report("Proxy not running", "Start the proxy.");
        _feature.Clear();
        _feature.Clear();

        _changes.ShouldBe(2);
    }

    [Fact]
    public void ANewProblem_ReplacesTheOldOne()
    {
        _feature.SetEnabled(true);

        _feature.Report("Proxy not installed", "Install the proxy.");
        _feature.Report("Proxy not running", "Start the proxy.");

        _feature.ReportedProblem.ShouldNotBeNull().Label.ShouldBe("Proxy not running");
        _changes.ShouldBe(2);
    }

    [Fact]
    public void ReportingNull_ClearsTheProblem()
    {
        _feature.SetEnabled(true);

        _feature.Report(new PluginFeatureProblem("Proxy not running", "Start the proxy."));
        _feature.ReportedProblem.ShouldBe(new PluginFeatureProblem("Proxy not running", "Start the proxy."));

        _feature.Report(null);
        _feature.ReportedProblem.ShouldBeNull();
        _changes.ShouldBe(2);
    }

    [Fact]
    public void ProblemsReportedWhileDisabled_AreIgnored()
    {
        _feature.Report("Proxy not running", "Start the proxy.");

        _feature.ReportedProblem.ShouldBeNull();
        _changes.ShouldBe(0);
    }

    [Fact]
    public void DisablingTheFeature_ClearsItsProblem()
    {
        _feature.SetEnabled(true);
        _feature.Report("Proxy not running", "Start the proxy.");

        _feature.SetEnabled(false);

        _feature.ReportedProblem.ShouldBeNull();
        _changes.ShouldBe(2);
    }

    [Fact]
    public void AFeatureThatFailsToEnable_KeepsNoProblem()
    {
        _feature.ReportAndFailOnEnable = true;

        Should.Throw<Exception>(() => _feature.SetEnabled(true));

        _feature.IsEnabled.ShouldBeFalse();
        _feature.ReportedProblem.ShouldBeNull();
    }

    [Theory]
    [InlineData("", "Start the proxy.")]
    [InlineData("Proxy not running", " ")]
    public void ProblemsNeedALabelAndADescription(string label, string description)
    {
        _feature.SetEnabled(true);

        Should.Throw<ArgumentException>(() => _feature.Report(label, description));
    }

    public void Dispose()
    {
        _feature.SetEnabled(false);
        _plugin.Dispose();
    }

    private sealed class ProblemFeature : PluginFeature
    {
        public bool ReportAndFailOnEnable { get; set; }

        public override void Enable()
        {
            if (!ReportAndFailOnEnable)
                return;

            Report("Proxy not running", "Start the proxy.");
            throw new InvalidOperationException("Enabling failed");
        }

        public override void Disable()
        {
        }

        public void Report(string label, string description)
        {
            ReportProblem(label, description);
        }

        public void Report(PluginFeatureProblem? problem)
        {
            ReportProblem(problem);
        }

        public void Clear()
        {
            ClearProblem();
        }
    }
}

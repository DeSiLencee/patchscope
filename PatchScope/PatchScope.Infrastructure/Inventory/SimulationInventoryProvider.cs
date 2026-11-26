using PatchScope.Core.Inventory;

namespace PatchScope.Infrastructure.Inventory;

public sealed class SimulationInventoryProvider : ISoftwareInventoryProvider
{
    public InventoryFixture Collect(ApplicationDefinition application, long serverId)
    {
        var scenario = (serverId - 1) % 11;
        var failure = scenario switch
        {
            6 => ScanOutcome.Unreachable,
            7 => ScanOutcome.AccessDenied,
            8 => ScanOutcome.IncompleteDetection,
            9 => ScanOutcome.ScanFailed,
            10 => ScanOutcome.Unknown,
            _ => (ScanOutcome?)null
        };
        if (failure is { } outcome) return new(outcome, []);
        if (application.Rules.Count == 0 || application.Rules.Any(rule => rule.Source == DetectionSource.ApprovedExecutableVersion))
            return new(ScanOutcome.IncompleteDetection, []);
        if (scenario == 1) return new(ScanOutcome.NotInstalled, []);

        var rule = application.Rules.OrderBy(item => item.Id).First();
        var architecture = rule.Architecture != Architecture.Any ? rule.Architecture
            : rule.Source == DetectionSource.Uninstall32 ? Architecture.X86 : Architecture.X64;
        var versions = application.Strategy switch
        {
            VersionStrategy.Java when application.Category == ApplicationCategory.Runtime =>
                new[] { "8u391", "1.8.0_401", "8u421", "17.0.10+7" },
            VersionStrategy.Java => new[] { "17.0.9+7", "17.0.10+7", "17.0.11+7", "21.0.2+13" },
            VersionStrategy.Browser => new[] { "124.0.10.1", "124.0.20.1", "124.0.30.1", "123.0.99.1" },
            _ => new[] { "1.2.0", "1.10.0", "2.0.0", "2.1.0" }
        };
        var index = scenario switch { 0 => 1, 3 => 0, 4 => 2, _ => 1 };
        var instances = new List<FixtureInstallation>
        {
            new(rule.DisplayName, rule.Publisher, scenario == 5 ? "unrecognized-build" : versions[index], architecture, rule.Source)
        };

        if (scenario == 2)
        {
            var rule2 = application.Rules.FirstOrDefault(item => item.Source != rule.Source) ?? rule;
            var architecture2 = rule2.Architecture != Architecture.Any ? rule2.Architecture
                : rule2.Source == DetectionSource.Uninstall32 ? Architecture.X86 : Architecture.X64;
            instances.Add(new(rule2.DisplayName, rule2.Publisher, versions[3], architecture2, rule2.Source));
        }

        return new(instances.Count > 1 ? ScanOutcome.MultipleVersionsDetected : ScanOutcome.Installed, instances);
    }
}

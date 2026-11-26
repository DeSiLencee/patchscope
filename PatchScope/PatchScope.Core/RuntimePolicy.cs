namespace PatchScope.Core;

public static class RuntimePolicy
{
    public static void RequireSimulation(string environmentName, string? configuredMode)
    {
        if (!string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(configuredMode, "Simulation", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Part 1 requires the Development environment and explicit Simulation mode. Production is disabled.");
        }
    }
}

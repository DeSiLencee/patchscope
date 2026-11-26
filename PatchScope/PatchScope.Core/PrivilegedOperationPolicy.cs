namespace PatchScope.Core;

public static class PrivilegedOperationPolicy
{
    public static void EnsureAllowed(ManagedServer? server)
    {
        EnsureTargetIsUnprotected(server);
        throw new InvalidOperationException("Real privileged operations are disabled in simulation.");
    }

    public static void EnsureTargetIsUnprotected(ManagedServer? server)
    {
        if (server is null || server.IsProtected)
        {
            throw new InvalidOperationException("Unknown or protected servers cannot be targeted.");
        }
    }
}

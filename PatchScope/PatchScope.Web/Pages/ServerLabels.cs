using PatchScope.Core;

namespace PatchScope.Web.Pages;

internal static class ServerLabels
{
    public static string Display(ServerEnvironment environment) =>
        environment == ServerEnvironment.DisasterRecovery ? "Disaster Recovery" : environment.ToString();

    public static string Display(ConnectivityStatus status) =>
        status == ConnectivityStatus.AccessDenied ? "Access Denied" : status.ToString();
}

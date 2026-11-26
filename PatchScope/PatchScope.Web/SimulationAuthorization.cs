using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.Options;
using PatchScope.Core;
using PatchScope.Infrastructure;

namespace PatchScope.Web;

internal sealed class SimulationAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, Operator configured)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.Connection.RemoteIpAddress is not { } address || !IPAddress.IsLoopback(address))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, configured.Identifier) };
        claims.AddRange(configured.Permissions.Select(permission => new Claim("permission", permission.ToString())));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }

    internal static Operator ReadConfiguration(IConfiguration configuration)
    {
        var identifier = configuration["PatchScope:SimulationIdentity"];
        if (identifier is null || identifier.Length is < 1 or > 80 ||
            !identifier.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_'))
            throw new InvalidOperationException("An explicit local simulation identity is required.");

        var permissions = new HashSet<Permission>();
        foreach (var value in (configuration["PatchScope:SimulationPermissions"] ?? "")
                     .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!Enum.GetNames<Permission>().Contains(value, StringComparer.Ordinal))
                throw new InvalidOperationException("A configured simulation permission is invalid.");
            permissions.Add(Enum.Parse<Permission>(value));
        }

        return new Operator(identifier, permissions);
    }
}

internal sealed class AuditAuthorizationDenial : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler fallback = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy,
        PolicyAuthorizationResult result)
    {
        if (!result.Succeeded)
        {
            var actor = context.User.Identity?.IsAuthenticated == true
                ? context.RequestServices.GetRequiredService<Operator>()
                : new Operator("anonymous", new HashSet<Permission>());
            var audit = context.RequestServices.GetRequiredService<AuditLog>();
            var permission = policy.Requirements.OfType<ClaimsAuthorizationRequirement>()
                .Where(requirement => requirement.ClaimType == "permission")
                .SelectMany(requirement => requirement.AllowedValues ?? []).FirstOrDefault();
            audit.Add(actor, context.TraceIdentifier, "Authorization denied", "Permission",
                details: permission ?? "Page access", outcome: "Denied");
            await context.RequestServices.GetRequiredService<PatchScopeDbContext>().SaveChangesAsync();
        }

        await fallback.HandleAsync(next, context, policy, result);
    }
}

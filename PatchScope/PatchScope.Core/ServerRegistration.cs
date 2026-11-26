using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace PatchScope.Core;

public enum ServerEnvironment
{
    Other, Production, Test, Development,
    [Display(Name = "Disaster Recovery")] DisasterRecovery
}

public enum ConnectivityStatus
{
    Unknown, Online, Offline,
    [Display(Name = "Access Denied")] AccessDenied,
    Unreachable
}

public sealed record ServerRegistration(string Hostname, string ManagementAddress, string DisplayName,
    ServerEnvironment Environment, long? GroupId, string? Description, string? OperatingSystem,
    string? OperatingSystemVersion, string? IpAddress)
{
    private static readonly Regex Label = new(@"\A[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public static ServerRegistration Validate(ServerRegistration input)
    {
        var host = Required(input.Hostname, 63, "Hostname");
        if (!Label.IsMatch(host) || host.All(char.IsAsciiDigit))
            throw new ValidationFailure("Enter a valid hostname without a domain suffix.");

        if (!Enum.IsDefined(input.Environment))
            throw new ValidationFailure("Select a valid environment.");

        return input with
        {
            Hostname = host,
            ManagementAddress = NormalizeAddress(input.ManagementAddress),
            DisplayName = Required(input.DisplayName, 120, "Display name"),
            Description = Optional(input.Description, 500, "Description"),
            OperatingSystem = Optional(input.OperatingSystem, 120, "Operating system"),
            OperatingSystemVersion = Optional(input.OperatingSystemVersion, 80, "Operating system version"),
            IpAddress = Optional(input.IpAddress, 45, "IP address") is { } ip
                ? NormalizeIp(ip) ?? throw new ValidationFailure("Enter a valid IPv4 or IPv6 address.")
                : null
        };
    }

    public static string NormalizeAddress(string? input)
    {
        var address = Required(input, 254, "Management address");
        if (NormalizeIp(address) is { } ip)
            return ip;

        if (IPAddress.TryParse(address, out _))
            throw new ValidationFailure("Enter an IP address in standard notation.");

        var dns = address.EndsWith('.') ? address[..^1] : address;
        var labels = dns.Split('.');
        if (dns.Length > 253 || !labels.All(Label.IsMatch) || labels[^1].All(char.IsAsciiDigit))
            throw new ValidationFailure("Enter a hostname, fully qualified DNS name, or IP address.");

        return dns.ToLowerInvariant();
    }

    private static string? NormalizeIp(string address)
    {
        if (!address.All(c => char.IsAsciiHexDigit(c) || c is '.' or ':') ||
            !IPAddress.TryParse(address, out var ip))
            return null;

        if (ip.AddressFamily == AddressFamily.InterNetwork)
            return address == ip.ToString() ? address : null;

        return ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4().ToString() : ip.ToString();
    }

    public static string Required(string? value, int maximum, string field) =>
        Optional(value, maximum, field) ?? throw new ValidationFailure($"{field} is required.");

    public static string? Optional(string? value, int maximum, string field)
    {
        if (value is null)
            return null;
        if (value.Length > maximum || value.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')))
            throw new ValidationFailure($"{field} exceeds its length limit or contains invalid characters.");
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

public sealed class ValidationFailure(string message) : Exception(message);

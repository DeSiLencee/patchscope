using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Infrastructure;

namespace PatchScope.Web.Pages.Servers;

[Authorize(Policy = nameof(Permission.ViewServers))]
public sealed class IndexModel(PatchScopeDbContext database) : PageModel
{
    private const int PageSize = 25;
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public ServerEnvironment? Environment { get; set; }
    [BindProperty(SupportsGet = true)] public long? GroupId { get; set; }
    [BindProperty(SupportsGet = true)] public bool? Protected { get; set; }
    [BindProperty(SupportsGet = true)] public ConnectivityStatus? Connectivity { get; set; }
    [BindProperty(SupportsGet = true)] public bool Archived { get; set; }
    [BindProperty(SupportsGet = true)] public string? Sort { get; set; }
    [BindProperty(SupportsGet = true)] public bool Desc { get; set; }
    [BindProperty(SupportsGet = true)] public int Number { get; set; } = 1;

    public int Pages { get; private set; }
    public List<ManagedServer> Servers { get; private set; } = [];
    public List<ServerGroup> Groups { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Search = Search?.Trim();
        if (Search?.Length > 120)
            Search = Search[..120];

        var query = database.Servers.AsNoTracking().Where(server => server.IsArchived == Archived);
        if (!string.IsNullOrEmpty(Search))
        {
            var term = Search.ToUpperInvariant();
            query = query.Where(server => server.Name.ToUpper().Contains(term) ||
                (server.ManagementAddress != null && server.ManagementAddress.ToUpper().Contains(term)) ||
                (server.DisplayName != null && server.DisplayName.ToUpper().Contains(term)));
        }
        if (Environment is { } environment) query = query.Where(server => server.Environment == environment);
        if (GroupId is { } group) query = query.Where(server => server.GroupId == group);
        if (Protected is { } protection) query = query.Where(server => server.IsProtected == protection);
        if (Connectivity is { } connectivity) query = query.Where(server => server.Connectivity == connectivity);

        var ordered = Sort switch
        {
            "address" => Order(query, server => server.ManagementAddress),
            "environment" => Order(query, server => server.Environment),
            "group" => Order(query, server => server.Group!.Name),
            "os" => Order(query, server => server.OperatingSystem),
            "connectivity" => Order(query, server => server.Connectivity),
            "protection" => Order(query, server => server.IsProtected),
            "scan" => Order(query, server => server.LastScanUtc),
            _ => Order(query, server => server.DisplayName ?? server.Name)
        };
        Pages = Math.Max(1, (int)Math.Ceiling(await query.CountAsync() / (double)PageSize));
        Number = Math.Clamp(Number, 1, Pages);
        Servers = await ordered.ThenBy(server => server.Id).Include(server => server.Group)
            .Skip((Number - 1) * PageSize).Take(PageSize).ToListAsync();
        Groups = await database.Groups.AsNoTracking().OrderBy(item => item.Name).ToListAsync();
    }

    public Dictionary<string, string> Route(string? sort, bool descending, int number) => new()
    {
        ["search"] = Search ?? "", ["environment"] = Environment?.ToString() ?? "",
        ["groupId"] = GroupId?.ToString() ?? "", ["protected"] = Protected?.ToString() ?? "",
        ["connectivity"] = Connectivity?.ToString() ?? "", ["archived"] = Archived.ToString(),
        ["sort"] = sort ?? "", ["desc"] = descending.ToString(), ["number"] = number.ToString()
    };

    private IOrderedQueryable<ManagedServer> Order<T>(IQueryable<ManagedServer> query,
        System.Linq.Expressions.Expression<Func<ManagedServer, T>> column) =>
        Desc ? query.OrderByDescending(column) : query.OrderBy(column);
}

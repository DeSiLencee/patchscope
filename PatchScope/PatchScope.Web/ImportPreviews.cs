using Microsoft.Extensions.Caching.Memory;
using PatchScope.Core;
using PatchScope.Infrastructure;

namespace PatchScope.Web;

public sealed class ImportPreviews : IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 16 });

    public Guid Store(string actor, Guid session, IReadOnlyList<ServerRegistration> registrations)
    {
        var token = Guid.NewGuid();
        lock (cache)
        {
            cache.Set(token, new Preview(actor, session, registrations),
                new MemoryCacheEntryOptions().SetSize(1).SetAbsoluteExpiration(TimeSpan.FromMinutes(10)));
        }
        return token;
    }

    public IReadOnlyList<ServerRegistration>? Consume(Guid token, string actor, Guid session)
    {
        lock (cache)
        {
            if (!cache.TryGetValue<Preview>(token, out var preview) ||
                preview is null || preview.Actor != actor || preview.Session != session)
                return null;

            cache.Remove(token);
            return preview.Registrations;
        }
    }

    public void Dispose() => cache.Dispose();

    private sealed record Preview(string Actor, Guid Session, IReadOnlyList<ServerRegistration> Registrations);
}

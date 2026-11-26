using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;
using PatchScope.Core.Inventory;

namespace PatchScope.Infrastructure.Inventory;

public sealed class CatalogService(PatchScopeDbContext database, AuditLog audit)
{
    public async Task<long> SaveAsync(Operator actor, string correlation, long? id, Guid version, CatalogInput input)
    {
        await audit.RequireAsync(actor, Permission.ManageApplicationCatalog, correlation);
        input = input.Validate();
        await using var transaction = await database.Database.BeginTransactionAsync();
        var now = DateTime.UtcNow;
        var item = id is long existing ? await LoadAsync(existing, version)
            : new ApplicationDefinition { Enabled = true, CreatedAtUtc = now };
        if (await database.ApplicationDefinitions.AnyAsync(app => app.Id != item.Id && app.Name == input.Name))
            throw new ValidationFailure("An application with this name already exists.");
        if (item.Strategy != input.Strategy && item.Targets.Count != 0)
            throw new ValidationFailure("The strategy cannot change while target versions are configured.");
        if (item.Strategy != input.Strategy && id is not null &&
            await database.InventoryScans.AnyAsync(scan => scan.ApplicationId == item.Id))
            throw new ValidationFailure("The strategy cannot change after an application has inventory history.");

        item.Name = input.Name;
        item.Publisher = input.Publisher;
        item.Description = input.Description;
        item.Category = input.Category;
        item.Strategy = input.Strategy;
        Touch(item, now);
        if (id is null) database.ApplicationDefinitions.Add(item);

        var rule = input.RuleId is long ruleId
            ? item.Rules.SingleOrDefault(rule => rule.Id == ruleId)
                ?? throw new ValidationFailure("The selected rule does not belong to this application.")
            : input.AddRule ? null : item.Rules.OrderBy(rule => rule.Id).FirstOrDefault();
        if (rule is null && item.Rules.Count >= 16)
            throw new ValidationFailure("An application supports at most 16 detection rules.");
        var rulesChanged = rule is null || rule.DisplayName != input.RuleName || rule.Publisher != input.RulePublisher ||
            rule.Source != input.Source || rule.Architecture != input.Architecture || rule.ProductIdentifier != input.ProductIdentifier;
        if (rule is null)
        {
            rule = new ApplicationDetectionRule();
            item.Rules.Add(rule);
        }
        rule.DisplayName = input.RuleName;
        rule.Publisher = input.RulePublisher;
        rule.Source = input.Source;
        rule.Architecture = input.Architecture;
        rule.ProductIdentifier = input.ProductIdentifier;
        await SaveChangesAsync();
        audit.Add(actor, correlation, id is null ? "Application created" : "Application modified", "Application", item.Id);
        if (rulesChanged) audit.Add(actor, correlation, "Detection rules changed", "Application", item.Id);
        await SaveChangesAsync();
        await transaction.CommitAsync();
        return item.Id;
    }

    public async Task DisableAsync(Operator actor, string correlation, long id, Guid version)
    {
        await audit.RequireAsync(actor, Permission.ManageApplicationCatalog, correlation);
        var app = await LoadAsync(id, version);
        if (!app.Enabled) throw new ValidationFailure("The application is already disabled.");
        app.Enabled = false;
        Touch(app, DateTime.UtcNow);
        audit.Add(actor, correlation, "Application disabled", "Application", id);
        await SaveChangesAsync();
    }

    public async Task SetTargetAsync(Operator actor, string correlation, long id, Guid version, TargetInput input)
    {
        await audit.RequireAsync(actor, Permission.ManageTargetVersions, correlation);
        var app = await LoadAsync(id, version);
        var product = CatalogInput.Literal(input.Product, "Product");
        var publisher = CatalogInput.Literal(input.Publisher, "Publisher");
        var raw = ServerRegistration.Required(input.RawVersion, 64, "Target version");
        if (!Enum.IsDefined(input.Architecture) || input.ReleaseTrack < 0 ||
            InventoryVersions.Parse(raw, app.Strategy) is not { } parsed ||
            (input.ReleaseTrack > 0 && parsed.Track != input.ReleaseTrack) ||
            (app.Strategy == VersionStrategy.Java && input.ReleaseTrack == 0))
            throw new ValidationFailure("Enter a supported target version and matching release track. Java requires an explicit track.");

        var target = app.Targets.SingleOrDefault(target =>
            target.Product.Equals(product, StringComparison.OrdinalIgnoreCase) &&
            target.Publisher.Equals(publisher, StringComparison.OrdinalIgnoreCase) &&
            target.ReleaseTrack == input.ReleaseTrack && target.Architecture == input.Architecture);
        if (target is null)
        {
            if (app.Targets.Count >= 32) throw new ValidationFailure("This application has reached its target limit.");
            target = new ApplicationTargetVersion
            {
                Product = product, Publisher = publisher, ReleaseTrack = input.ReleaseTrack, Architecture = input.Architecture
            };
            app.Targets.Add(target);
        }
        target.RawVersion = raw;
        target.UpdatedAtUtc = DateTime.UtcNow;
        Touch(app, target.UpdatedAtUtc);
        audit.Add(actor, correlation, "Target version changed", "Application", id);
        await SaveChangesAsync();
    }

    private async Task<ApplicationDefinition> LoadAsync(long id, Guid version)
    {
        var app = await database.ApplicationDefinitions.Include(item => item.Rules).Include(item => item.Targets)
            .AsSplitQuery().SingleOrDefaultAsync(item => item.Id == id);
        if (app is null || app.Version != version)
            throw new ValidationFailure("The application is missing or has changed. Reload and retry.");
        return app;
    }

    private async Task SaveChangesAsync()
    {
        try { await database.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { throw new ValidationFailure("The application changed. Reload and retry."); }
        catch (DbUpdateException failure) when (failure.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        { throw new ValidationFailure("A matching definition or target already exists."); }
    }

    private static void Touch(ApplicationDefinition app, DateTime now)
    {
        app.UpdatedAtUtc = now;
        app.Version = Guid.NewGuid();
    }

    public static async Task SeedAsync(PatchScopeDbContext database)
    {
        string[] names = ["Oracle Java Runtime Environment", "Java Development Kit", "Google Chrome", "Microsoft Edge"];
        string[] publishers = ["Oracle", "Eclipse Adoptium", "Google", "Microsoft"];
        var now = DateTime.UtcNow;
        await using var transaction = await database.Database.BeginTransactionAsync();
        if (await database.ApplicationDefinitions.AnyAsync()) return;
        var seeded = new List<ApplicationDefinition>();
        for (var i = 0; i < names.Length; i++)
        {
            var app = new ApplicationDefinition
            {
                Name = names[i], Publisher = publishers[i], Enabled = true, BuiltIn = true,
                Category = i == 0 ? ApplicationCategory.Runtime : i == 1 ? ApplicationCategory.Development : ApplicationCategory.Browser,
                Strategy = i < 2 ? VersionStrategy.Java : VersionStrategy.Browser,
                CreatedAtUtc = now, UpdatedAtUtc = now, Version = Guid.NewGuid()
            };
            app.Rules.Add(new ApplicationDetectionRule { DisplayName = names[i], Publisher = publishers[i], Source = DetectionSource.Uninstall64 });
            app.Rules.Add(new ApplicationDetectionRule
            {
                DisplayName = names[i], Publisher = i == 1 ? "Amazon Corretto" : publishers[i],
                Source = DetectionSource.Uninstall32
            });
            seeded.Add(app);
        }
        database.ApplicationDefinitions.AddRange(seeded);
        await database.SaveChangesAsync();
        var audit = new AuditLog(database);
        var actor = new Operator("system-catalog", new HashSet<Permission>());
        var correlation = Guid.NewGuid().ToString("N");
        foreach (var app in seeded)
            audit.Add(actor, correlation, "Built-in application initialized", "Application", app.Id);
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}

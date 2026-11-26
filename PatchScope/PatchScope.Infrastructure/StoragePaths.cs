using Microsoft.Data.Sqlite;

namespace PatchScope.Infrastructure;

public sealed class StoragePaths
{
    private StoragePaths(string root) => Root = root;

    public string Root { get; }
    public string Data => Path.Combine(Root, "Data");
    public string Packages => Path.Combine(Root, "Packages");
    public string Logs => Path.Combine(Root, "Logs");
    public string Backups => Path.Combine(Root, "Backups");
    public string Database => Path.Combine(Data, "patchscope.db");

    public static StoragePaths ForSimulation(string? configuredRoot, string contentRoot, string webRoot)
    {
        var root = string.IsNullOrWhiteSpace(configuredRoot)
            ? Path.GetFullPath(Path.Combine(contentRoot, "..", ".patchscope"))
            : Path.GetFullPath(configuredRoot, contentRoot);

        if (Contains(root, webRoot) || Contains(webRoot, root))
        {
            throw new InvalidOperationException("Runtime storage and the web root must not overlap.");
        }

        RequireNoLinks(webRoot);
        return new StoragePaths(root);
    }

    public void Initialize()
    {
        foreach (var directory in new[] { Data, Packages, Logs, Backups })
        {
            RequireNoLinks(directory);
            if (OperatingSystem.IsWindows())
            {
                Directory.CreateDirectory(directory);
            }
            else
            {
                Directory.CreateDirectory(directory,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        foreach (var suffix in new[] { "", "-wal", "-shm", "-journal" })
        {
            RequireNoLinks(Database + suffix);
        }
    }

    public string CreateConnectionString() => new SqliteConnectionStringBuilder
    {
        DataSource = Database,
        ForeignKeys = true
    }.ToString();

    private static bool Contains(string parent, string child)
    {
        var separator = Path.DirectorySeparatorChar;
        var prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent));
        var target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(child));
        return target.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
            target.StartsWith(Path.EndsInDirectorySeparator(prefix) ? prefix : prefix + separator,
                StringComparison.OrdinalIgnoreCase);
    }

    private static void RequireNoLinks(string path)
    {
        for (var entry = new FileInfo(path); entry is not null;
             entry = entry.Directory is { } parent ? new FileInfo(parent.FullName) : null)
        {
            if (entry.LinkTarget is not null ||
                (entry.Attributes != (FileAttributes)(-1) &&
                 entry.Attributes.HasFlag(FileAttributes.ReparsePoint)))
            {
                throw new InvalidOperationException("Runtime storage and the web root require link-free paths.");
            }
        }
    }
}

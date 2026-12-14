namespace RecipeWarden.Infrastructure.Backup;

/// <summary>
/// FR-BKP-12 (#51, ADR 0064): the kernel's mount table, read fresh on every call so a share that drops or comes back is
/// seen at once. Faked in tests.
/// </summary>
public interface IMountTable
{
    /// <summary>The text of <c>/proc/self/mountinfo</c>, or null where there is none (not Linux).</summary>
    string? ReadMountInfo();
}

/// <summary>Reads <c>/proc/self/mountinfo</c>; inside the systemd sandbox it shows the same mounts as the host.</summary>
public sealed class ProcMountTable : IMountTable
{
    public const string Path = "/proc/self/mountinfo";

    public string? ReadMountInfo()
    {
        try
        {
            return File.Exists(Path) ? File.ReadAllText(Path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

/// <summary>Absolute paths with every symlink resolved (realpath without P/Invoke), for the mount lookup.</summary>
public static class RealPath
{
    private const int MaxLinks = 40;

    /// <summary>The real path of <paramref name="path"/>; parts that do not exist are kept as written.</summary>
    public static string Resolve(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var current = "/";
        var pending = new Queue<string>(System.IO.Path.GetFullPath(path).Split('/', StringSplitOptions.RemoveEmptyEntries));
        var links = 0;
        while (pending.Count > 0)
        {
            var next = System.IO.Path.Combine(current, pending.Dequeue());
            FileSystemInfo info = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
            if (info.Exists && info.LinkTarget is { } target && links++ < MaxLinks)
            {
                var resolved = System.IO.Path.GetFullPath(target, current);
                var rest = pending.ToArray();
                pending = new Queue<string>(resolved.Split('/', StringSplitOptions.RemoveEmptyEntries).Concat(rest));
                current = "/";
                continue;
            }

            current = next;
        }

        return current;
    }
}

using System.Text;

namespace RecipeWarden.Core.Backup;

/// <summary>One line of <c>/proc/self/mountinfo</c>: where a filesystem is mounted, its device, type and source.</summary>
public sealed record MountEntry(string MountPoint, string Device, string FsType, string Source)
{
    /// <summary>How the Health page and apply-config show it, e.g. "//nas/backups (cifs)".</summary>
    public string Describe() => $"{Source} ({FsType})";
}

/// <summary>Whether a backup folder is on its own mount, and which.</summary>
public sealed record MountVerdict(bool IsMounted, MountEntry? Mount)
{
    /// <summary>The mount table could not be read (not Linux); nothing can be said, so nothing is refused.</summary>
    public static MountVerdict Unknown { get; } = new(true, null);
}

/// <summary>
/// FR-BKP-12 (#51, ADR 0064): a NAS share that is not mounted leaves its mount point as an empty folder on the server's
/// own disk. Instead of a marker file the server owner creates (and may delete), the app asks the kernel: a backup
/// folder counts as mounted only when the filesystem holding it is not the one holding <c>/</c> or the data directory.
/// Devices (major:minor) are compared, so a bind mount of a local folder is still local and a bind mount of a share is
/// still the share. Pure: mountinfo text in, verdict out.
/// </summary>
public static class MountRules
{
    public const string NotMountedMessage = "The backup folder is not mounted (it is on this server's own disk). Nothing was written.";

    /// <summary>Health page: what an unmounted backup folder shows.</summary>
    public static string NotMountedHealth(string folder) => $"{folder} is not mounted (it is on this server's own disk); backups to it stop until it is.";

    /// <summary>
    /// The entries of a mountinfo text, in order. Format (proc(5)): <c>id parent major:minor root mountpoint options
    /// [optional fields] - fstype source superoptions</c>; octal escapes (<c>\040</c> for a space) are decoded.
    /// Malformed lines are skipped.
    /// </summary>
    public static IReadOnlyList<MountEntry> Parse(string? mountInfo)
    {
        var entries = new List<MountEntry>();
        foreach (var line in (mountInfo ?? string.Empty).Split('\n'))
        {
            var fields = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var dash = Array.IndexOf(fields, "-");
            if (fields.Length < 7 || dash < 6 || dash + 2 >= fields.Length || !fields[2].Contains(':', StringComparison.Ordinal))
            {
                continue;
            }

            entries.Add(new MountEntry(Unescape(fields[4]), fields[2], Unescape(fields[dash + 1]), Unescape(fields[dash + 2])));
        }

        return entries;
    }

    /// <summary>
    /// The mount holding <paramref name="realPath"/> (an absolute path with symlinks already resolved): the longest
    /// matching mount point; for the same mount point, the one listed last (it is on top).
    /// </summary>
    public static MountEntry? Find(IReadOnlyList<MountEntry> mounts, string realPath)
    {
        ArgumentNullException.ThrowIfNull(mounts);
        ArgumentNullException.ThrowIfNull(realPath);
        var path = Trim(realPath);
        MountEntry? best = null;
        foreach (var m in mounts)
        {
            var mp = Trim(m.MountPoint);
            var holds = mp == "/" || path == mp || path.StartsWith(mp + "/", StringComparison.Ordinal);
            if (holds && (best is null || mp.Length >= Trim(best.MountPoint).Length))
            {
                best = m;
            }
        }

        return best;
    }

    /// <summary>
    /// Whether <paramref name="folderRealPath"/> is on its own mount: not on the device of <c>/</c> nor of
    /// <paramref name="dataRealPath"/>. With no usable mount table the verdict is <see cref="MountVerdict.Unknown"/>.
    /// </summary>
    public static MountVerdict Check(string? mountInfo, string folderRealPath, string dataRealPath)
    {
        var mounts = Parse(mountInfo);
        var folder = Find(mounts, folderRealPath);
        var root = Find(mounts, "/");
        if (folder is null || root is null)
        {
            return MountVerdict.Unknown;
        }

        var data = Find(mounts, dataRealPath);
        var local = folder.Device == root.Device || (data is not null && folder.Device == data.Device);
        return new MountVerdict(!local, folder);
    }

    private static string Trim(string path) => path.Length > 1 ? path.TrimEnd('/') : path;

    /// <summary>proc(5) escapes space, tab, newline and backslash as \040, \011, \012 and \134.</summary>
    private static string Unescape(string field)
    {
        if (!field.Contains('\\', StringComparison.Ordinal))
        {
            return field;
        }

        var sb = new StringBuilder(field.Length);
        for (var i = 0; i < field.Length; i++)
        {
            if (field[i] == '\\' && i + 4 <= field.Length && IsOctal(field.AsSpan(i + 1, 3)))
            {
                sb.Append((char)Convert.ToInt32(field.Substring(i + 1, 3), 8));
                i += 3;
            }
            else
            {
                sb.Append(field[i]);
            }
        }

        return sb.ToString();
    }

    private static bool IsOctal(ReadOnlySpan<char> s)
    {
        foreach (var c in s)
        {
            if (c is < '0' or > '7')
            {
                return false;
            }
        }

        return true;
    }
}

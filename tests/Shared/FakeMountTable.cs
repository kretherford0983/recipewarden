using RecipeWarden.Infrastructure.Backup;

namespace RecipeWarden.Tests.Shared;

/// <summary>
/// FR-BKP-12 (#51): a mount table for tests. "/" is the local disk; each folder passed to <see cref="Mount"/> is its own
/// CIFS share until <see cref="Unmount"/>. Test folders live in the temp directory, which is on the root disk, so the
/// real /proc/self/mountinfo would call them unmounted.
/// </summary>
internal sealed class FakeMountTable : IMountTable
{
    private readonly object gate = new();
    private readonly List<string> mounted = [];

    public FakeMountTable Mount(string folder)
    {
        lock (gate)
        {
            mounted.Add(RealPath.Resolve(folder).TrimEnd('/'));
        }

        return this;
    }

    public void Unmount(string folder)
    {
        lock (gate)
        {
            mounted.Remove(RealPath.Resolve(folder).TrimEnd('/'));
        }
    }

    public string? ReadMountInfo()
    {
        lock (gate)
        {
            var lines = new List<string> { "1 0 8:1 / / rw,relatime - ext4 /dev/sda1 rw" };
            for (var i = 0; i < mounted.Count; i++)
            {
                var path = mounted[i].Replace(" ", "\\040", StringComparison.Ordinal);
                lines.Add($"{i + 10} 1 0:{i + 60} / {path} rw,relatime - cifs //nas.example/share{i} rw");
            }

            return string.Join('\n', lines);
        }
    }
}

using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using RecipeWarden.Core.Backup;
using RecipeWarden.Infrastructure.Data;

namespace RecipeWarden.Infrastructure.Backup;

/// <summary>Backup settings from the server owner's config file (FR-BKP-08, section 9.6.1).</summary>
public sealed class BackupOptions
{
    public const string SectionName = "Backup";

    /// <summary>Folders the app may write backups to. Only the server owner edits this list (then runs apply-config).</summary>
    public List<string> AllowedFolders { get; } = [];

    /// <summary>
    /// FR-BKP-12 (#51, ADR 0064): folders deliberately on the server's own disk. They are allowed like
    /// <see cref="AllowedFolders"/> but skip the mount check; every other added folder must be a mounted share or disk.
    /// </summary>
    public List<string> LocalFolders { get; } = [];

    /// <summary>Config files copied into archives for reference (never applied on restore, ADR 0040).</summary>
    public List<string> ConfigFiles { get; } = [];

    /// <summary>Largest archive accepted by the upload form (Cloudflare's free plan stops uploads at 100 MB).</summary>
    public long MaxUploadBytes { get; set; } = 100L * 1024 * 1024;

    public static BackupOptions From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var o = new BackupOptions();
        foreach (var c in configuration.GetSection(SectionName + ":AllowedFolders").GetChildren())
        {
            if (c.Value is not null)
            {
                o.AllowedFolders.Add(c.Value);
            }
        }

        foreach (var c in configuration.GetSection(SectionName + ":LocalFolders").GetChildren())
        {
            if (c.Value is not null)
            {
                o.LocalFolders.Add(c.Value);
            }
        }

        if (long.TryParse(configuration[SectionName + ":MaxUploadBytes"], out var max) && max > 0)
        {
            o.MaxUploadBytes = max;
        }

        var configPath = Environment.GetEnvironmentVariable("RECIPEWARDEN_CONFIG");
        if (!string.IsNullOrEmpty(configPath))
        {
            o.ConfigFiles.Add(configPath);
            o.ConfigFiles.Add(Path.Combine(Path.GetDirectoryName(configPath) ?? "/", "network.json"));
        }

        return o;
    }
}

/// <summary>The result of checking or testing a folder; <see cref="Mount"/> is the share or disk holding it, when known.</summary>
public sealed record FolderCheck(string Folder, FolderProblem Problem, string Message)
{
    public bool Ok => Problem == FolderProblem.None;

    public MountEntry? Mount { get; init; }
}

/// <summary>
/// FR-BKP-08, 10 to 12, SEC-74: the folders backups may go to (the built-in local folder, Backup:AllowedFolders and
/// Backup:LocalFolders), the mount check (#51, ADR 0064) and the Test button's write-and-delete probe.
/// </summary>
public sealed class BackupFolders(BackupOptions options, DataOptions data, IMountTable mounts)
{
    /// <summary>The built-in local folder first, then every valid configured folder, normalized and without duplicates.</summary>
    public IReadOnlyList<string> Allowed()
    {
        var local = Local;
        var configured = BackupFolderPolicy.Validate(options.AllowedFolders.Concat(options.LocalFolders), Probe).Folders;
        return new[] { local }.Concat(configured.Where(f => f != local)).ToList();
    }

    public string Local => BackupFolderPolicy.Normalize(data.BackupsDirectory);

    /// <summary>The built-in folder, and Backup:LocalFolders: on the server's own disk on purpose (no mount check).</summary>
    public bool IsLocalByChoice(string folder) =>
        folder == Local || options.LocalFolders.Where(f => !string.IsNullOrWhiteSpace(f)).Select(BackupFolderPolicy.Normalize).Contains(folder);

    /// <summary>SEC-74: the allowed entry matching the request, or null.</summary>
    public string? Resolve(string? requested) => BackupDestinationRules.Resolve(requested, Allowed());

    /// <summary>The built-in folder lives inside the data directory; the app creates it (ADR 0037). No marker is written.</summary>
    public void EnsureLocal() => Directory.CreateDirectory(Local);

    /// <summary>
    /// FR-BKP-12 (#51, ADR 0064): before every run, Test and Health check, a folder other than the built-in one and
    /// Backup:LocalFolders must be on its own mount (not the disk holding "/" or the data directory), read from the
    /// kernel's mount table. Otherwise nothing is written. Marker files from earlier versions are ignored.
    /// </summary>
    public FolderCheck CheckMount(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        if (folder == Local)
        {
            try
            {
                EnsureLocal();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Fail(folder, ex);
            }
        }

        if (!Directory.Exists(folder))
        {
            var missing = IsLocalByChoice(folder) ? FolderProblem.NotFound : FolderProblem.NotMounted;
            return new FolderCheck(folder, missing, BackupDestinationRules.Describe(missing));
        }

        var verdict = MountRules.Check(mounts.ReadMountInfo(), RealPath.Resolve(folder), RealPath.Resolve(data.Directory));
        if (!verdict.IsMounted && !IsLocalByChoice(folder))
        {
            return new FolderCheck(folder, FolderProblem.NotMounted, BackupDestinationRules.Describe(FolderProblem.NotMounted)) { Mount = verdict.Mount };
        }

        return new FolderCheck(folder, FolderProblem.None, BackupDestinationRules.Describe(FolderProblem.None)) { Mount = verdict.Mount };
    }

    /// <summary>FR-BKP-11: writes and deletes .recipewarden-write-test-&lt;random&gt;, reporting the OS error with a hint.</summary>
    public FolderCheck Test(string folder)
    {
        var mount = CheckMount(folder);
        if (!mount.Ok)
        {
            return mount;
        }

        var probe = Path.Combine(folder, BackupDestinationRules.ProbePrefix + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8)));
        try
        {
            File.WriteAllText(probe, "test");
            File.Delete(probe);
            return mount;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(probe);
            return Fail(folder, ex);
        }
    }

    /// <summary>Maps an OS error to the problem and message shown to the Admin.</summary>
    public static FolderCheck Fail(string folder, Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        var problem = Classify(ex);
        return new FolderCheck(folder, problem, BackupDestinationRules.Describe(problem, ex.Message));
    }

    public static FolderProblem Classify(Exception ex) => ex switch
    {
        DirectoryNotFoundException => FolderProblem.NotFound,
        UnauthorizedAccessException when ex.Message.Contains("Read-only", StringComparison.OrdinalIgnoreCase) => FolderProblem.ReadOnly,
        UnauthorizedAccessException => FolderProblem.PermissionDenied,
        IOException when ex.Message.Contains("Read-only file system", StringComparison.OrdinalIgnoreCase) => FolderProblem.ReadOnly,
        IOException when ex.Message.Contains("No space left", StringComparison.OrdinalIgnoreCase) => FolderProblem.NoSpace,
        IOException when ex.Message.Contains("Permission denied", StringComparison.OrdinalIgnoreCase) => FolderProblem.PermissionDenied,
        _ => FolderProblem.Other,
    };

    private static PathKind Probe(string path) =>
        Directory.Exists(path) ? PathKind.Directory : File.Exists(path) ? PathKind.File : PathKind.Missing;

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // nothing more to do; the error was already reported
        }
    }
}

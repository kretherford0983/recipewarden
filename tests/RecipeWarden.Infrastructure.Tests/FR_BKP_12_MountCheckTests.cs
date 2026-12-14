using Microsoft.Extensions.DependencyInjection;
using RecipeWarden.Core.Backup;
using RecipeWarden.Infrastructure.Backup;

namespace RecipeWarden.Infrastructure.Tests;

/// <summary>
/// FR-BKP-12, AC-88 (#51, ADR 0064): backups go to a share only while it is mounted, checked in the kernel's mount table
/// instead of a marker file; Backup:LocalFolders are on this server's disk on purpose; symlinks are resolved first.
/// </summary>
[Trait("Req", "FR-BKP-12")]
[Trait("Req", "AC-88")]
public sealed class FR_BKP_12_MountCheckTests
{
    private static BackupFolders Folders(BackupTestScope s) => s.Services.GetRequiredService<BackupFolders>();

    [Fact]
    public async Task A_mounted_share_without_a_marker_file_passes_Test_and_gets_the_archive()
    {
        await using var s = await BackupTestScope.CreateAsync();
        File.Exists(Path.Combine(s.Nas, BackupDestinationRules.RetiredMarkerFileName)).ShouldBeFalse();

        var test = Folders(s).Test(s.Nas);

        test.Ok.ShouldBeTrue();
        test.Mount.ShouldNotBeNull().Describe().ShouldBe("//nas.example/share0 (cifs)");
        (await s.BackupAsync(folder: s.Nas)).Error.ShouldBeNull();
        Directory.GetFiles(s.Nas, "backup-*").ShouldHaveSingleItem();
    }

    [Fact]
    public async Task An_unmounted_share_fails_Test_and_the_run_and_nothing_is_written()
    {
        await using var s = await BackupTestScope.CreateAsync(nasMounted: false);
        await File.WriteAllTextAsync(Path.Combine(s.Nas, BackupDestinationRules.RetiredMarkerFileName), "", BackupTestScope.Ct); // ignored now

        var test = Folders(s).Test(s.Nas);

        test.Problem.ShouldBe(FolderProblem.NotMounted);
        test.Message.ShouldBe(MountRules.NotMountedMessage);
        (await s.BackupAsync(folder: s.Nas)).Error.ShouldBe(MountRules.NotMountedMessage);
        Directory.GetFiles(s.Nas).Select(Path.GetFileName).ShouldBe([BackupDestinationRules.RetiredMarkerFileName]);
    }

    [Fact]
    public async Task A_missing_mount_point_is_reported_as_not_mounted()
    {
        await using var s = await BackupTestScope.CreateAsync();
        Directory.Delete(s.Nas, recursive: true);
        Folders(s).CheckMount(s.Nas).Problem.ShouldBe(FolderProblem.NotMounted);
    }

    [Fact]
    public async Task The_built_in_folder_works_on_the_root_disk()
    {
        await using var s = await BackupTestScope.CreateAsync();
        var check = Folders(s).CheckMount(s.Data.BackupsDirectory.TrimEnd('/'));
        check.Ok.ShouldBeTrue();
        (await s.BackupAsync()).Error.ShouldBeNull();
    }

    [Fact]
    public async Task A_local_folder_listed_in_LocalFolders_is_allowed_without_a_mount()
    {
        var local = Path.Combine(Path.GetTempPath(), "rw-local-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(local);
        try
        {
            await using var s = await BackupTestScope.CreateAsync(settings: new Dictionary<string, string?> { ["Backup:LocalFolders:0"] = local });
            var folders = Folders(s);

            folders.Allowed().ShouldContain(local);
            folders.IsLocalByChoice(local).ShouldBeTrue();
            folders.IsLocalByChoice(s.Nas).ShouldBeFalse();
            folders.Test(local).Ok.ShouldBeTrue();
            (await s.BackupAsync(folder: local)).Error.ShouldBeNull();
            Directory.GetFiles(local, "backup-*").ShouldHaveSingleItem();

            Directory.Delete(local, recursive: true);
            folders.CheckMount(local).Problem.ShouldBe(FolderProblem.NotFound);
        }
        finally
        {
            if (Directory.Exists(local))
            {
                Directory.Delete(local, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Symlinks_are_resolved_before_the_mount_lookup()
    {
        var root = Path.Combine(Path.GetTempPath(), "rw-link-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var share = Directory.CreateDirectory(Path.Combine(root, "share")).FullName;
            var link = Path.Combine(root, "backups-link");
            Directory.CreateSymbolicLink(link, share);
            var plain = Directory.CreateDirectory(Path.Combine(root, "plain")).FullName;
            var plainLink = Path.Combine(root, "plain-link");
            Directory.CreateSymbolicLink(plainLink, plain);

            RealPath.Resolve(link).ShouldBe(RealPath.Resolve(share));
            RealPath.Resolve(Path.Combine(link, "sub")).ShouldBe(RealPath.Resolve(share) + "/sub");

            await using var s = await BackupTestScope.CreateAsync(settings: new Dictionary<string, string?>
            {
                ["Backup:AllowedFolders:1"] = link,
                ["Backup:AllowedFolders:2"] = plainLink,
            });
            s.Mounts.Mount(share);

            Folders(s).CheckMount(link).Ok.ShouldBeTrue("the link points into the mounted share");
            Folders(s).CheckMount(plainLink).Problem.ShouldBe(FolderProblem.NotMounted, "the link points to the root disk");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void The_real_mount_table_is_read_on_Linux()
    {
        var text = new ProcMountTable().ReadMountInfo();
        if (OperatingSystem.IsLinux())
        {
            MountRules.Find(MountRules.Parse(text.ShouldNotBeNull()), "/").ShouldNotBeNull();
        }
        else
        {
            text.ShouldBeNull();
        }
    }
}

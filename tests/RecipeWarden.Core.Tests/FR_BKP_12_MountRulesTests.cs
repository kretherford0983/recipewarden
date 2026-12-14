using RecipeWarden.Core.Backup;

namespace RecipeWarden.Core.Tests;

/// <summary>
/// FR-BKP-12, AC-88 (#51, ADR 0064): a backup folder counts as mounted only when it is not on the device of "/" or of the
/// data directory, read from /proc/self/mountinfo text.
/// </summary>
[Trait("Req", "FR-BKP-12")]
[Trait("Req", "AC-88")]
public sealed class FR_BKP_12_MountRulesTests
{
    private const string Table = """
        22 1 8:2 / / rw,relatime shared:1 - ext4 /dev/sda2 rw,errors=remount-ro
        25 22 0:23 / /proc rw,nosuid,nodev,noexec,relatime shared:12 - proc proc rw
        30 22 8:2 / /mnt rw,relatime shared:1 - ext4 /dev/sda2 rw
        39 30 0:40 / /mnt/RecipeWarden-Backups rw,relatime shared:29 - autofs systemd-1 rw,fd=50
        40 39 0:45 / /mnt/RecipeWarden-Backups rw,relatime shared:30 - cifs //nas.example/RecipeWardenBackups rw,vers=3.1.1
        41 22 8:2 /srv/local /mnt/bind-local rw,relatime shared:1 - ext4 /dev/sda2 rw
        42 22 0:45 /sub /mnt/bind-share rw,relatime - cifs //nas.example/RecipeWardenBackups rw
        43 22 8:17 / /var/lib/recipewarden rw,relatime - ext4 /dev/sdb1 rw
        44 22 0:50 / /mnt/My\040Share rw,relatime - nfs4 nas.example:/export/My\040Share rw
        45 22 8:33 / /media/usb rw,nosuid shared:40 - exfat /dev/sdc1 rw
        bad line without enough fields
        """;

    private const string Data = "/var/lib/recipewarden";

    [Fact]
    public void Lines_are_parsed_with_escapes_and_bad_lines_skipped()
    {
        var entries = MountRules.Parse(Table);
        entries.Count.ShouldBe(10);
        entries[0].ShouldBe(new MountEntry("/", "8:2", "ext4", "/dev/sda2"));
        entries.ShouldContain(new MountEntry("/mnt/My Share", "0:50", "nfs4", "nas.example:/export/My Share"));
        entries[4].Describe().ShouldBe("//nas.example/RecipeWardenBackups (cifs)");
        MountRules.Parse(null).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/mnt/RecipeWarden-Backups", true, "cifs")]          // the share (on top of its automount)
    [InlineData("/mnt/RecipeWarden-Backups/2026/", true, "cifs")]    // a folder below the mount point
    [InlineData("/mnt/RecipeWarden-BackupsOld", false, "ext4")]      // a sibling that only shares a prefix
    [InlineData("/mnt/empty-mount-point", false, "ext4")]            // nested under /mnt on the root disk
    [InlineData("/srv/recipewarden-backups", false, "ext4")]         // plain local folder
    [InlineData("/mnt/bind-local", false, "ext4")]                   // bind mount of a local folder: still local
    [InlineData("/mnt/bind-share/x", true, "cifs")]                  // bind mount of the share: still the share
    [InlineData("/mnt/My Share", true, "nfs4")]                      // escaped space in the mount point
    [InlineData("/media/usb/backups", true, "exfat")]                // a second disk counts as its own mount
    [InlineData("/var/lib/recipewarden/backups", false, "ext4")]     // on the data directory's disk
    public void A_folder_is_mounted_only_when_it_is_off_the_root_and_data_disks(string folder, bool mounted, string fsType)
    {
        var verdict = MountRules.Check(Table, folder, Data);
        verdict.IsMounted.ShouldBe(mounted);
        verdict.Mount!.FsType.ShouldBe(fsType);
    }

    [Fact]
    public void Without_a_mount_table_nothing_is_refused()
    {
        MountRules.Check(null, "/mnt/x", Data).ShouldBe(MountVerdict.Unknown);
        MountRules.Check("garbage", "/mnt/x", Data).IsMounted.ShouldBeTrue();
        MountRules.Check("40 22 0:45 / /mnt/x rw - cifs //nas/x rw", "/mnt/x", Data).ShouldBe(MountVerdict.Unknown); // no "/" entry
    }

    [Fact]
    public void Find_picks_the_longest_mount_point()
    {
        var mounts = MountRules.Parse(Table);
        MountRules.Find(mounts, "/mnt/RecipeWarden-Backups/a/b")!.Device.ShouldBe("0:45");
        MountRules.Find(mounts, "/etc")!.MountPoint.ShouldBe("/");
        MountRules.Find([], "/etc").ShouldBeNull();
    }

    [Fact]
    public void Messages_say_not_mounted()
    {
        MountRules.NotMountedMessage.ShouldContain("not mounted");
        MountRules.NotMountedMessage.ShouldContain("Nothing was written");
        MountRules.NotMountedHealth("/mnt/nas").ShouldStartWith("/mnt/nas is not mounted");
    }
}

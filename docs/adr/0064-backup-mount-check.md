# ADR 0064: Check the mount instead of a marker file

- Status: Accepted (owner, 2026-12-13: option B, the mount check; local folders allowed only when listed in
  `Backup:LocalFolders`, after comparing with PennyWarden). Issue #51.
- Requirements: FR-BKP-12 rewritten; FR-BKP-08, FR-BKP-09, FR-BKP-11, FR-OPS-02 and AC-88 amended.
- Amends: ADR 0037 item 4 (built-in folder marker). Related: PennyWarden BKP-APP-009.

## Context
FR-BKP-12 made the server owner `touch` an empty, hidden `.recipewarden-backup-target` in every backup folder. On
2026-12-12 it was deleted while tidying (it looks like a leftover from testing a mount), and the next morning Health
was Critical — "could not be measured (not mounted?)" and "the marker file … is missing" — although the CIFS share
was mounted and writable the whole time. A safety check that people delete by accident does more harm than good.

PennyWarden has no marker: it only checks that a listed folder exists and can be written, and its own setup example
lists a local `/srv/myapp-backups` beside a NAS mount. So it allows local folders, but a dropped share would quietly
fill the server's disk.

## Decision
- **The kernel decides (option B).** Before every run, every Test and on the Health page, the app reads
  `/proc/self/mountinfo`, resolves the folder's real path (symlinks first), finds the mount holding it (longest mount
  point; the last one listed for the same point, so a share mounted over its automount wins), and refuses the folder
  when that filesystem's device (major:minor) is the one holding `/` or the data directory: "The backup folder is not
  mounted (it is on this server's own disk). Nothing was written." Comparing devices means a bind mount of a local
  folder is still local and a bind mount of a share is still the share; a second disk (USB drive) counts as mounted.
  The parser and verdict are Core (`MountRules`, text in, verdict out); `IMountTable` reads the file and is faked in
  tests. Inside the systemd sandbox the service sees the host's mounts.
- **Local folders on purpose (owner, after the PennyWarden check).** `Backup:LocalFolders` lists folders that are
  deliberately on the server's disk. They are allowed like `Backup:AllowedFolders`, opened by apply-config the same
  way, and skip the mount check (a missing one is "No such file or directory"). The built-in `<data>/backups` is
  local too, as before. Everything else must be on its own mount.
- **No marker at all.** The app and the installer stop creating one; existing marker files are ignored and can be
  deleted (release note). `FolderProblem.MarkerMissing` becomes `NotMounted`.
- **apply-config** (and `--dry-run`) prints each folder's mount source and type (`/mnt/nas: //nas/rw (cifs)`), a
  "local" line for `Backup:LocalFolders`, and a **warning** — not an error, like a missing folder (FR-BKP-08) — for
  an added folder on the server's own disk. Nothing is printed where there is no mount table.
- **Health** shows "<folder> is not mounted (it is on this server's own disk); backups to it stop until it is" for an
  unmounted share, and "… free of … on //nas/rw (cifs)" when it is mounted; "could not be measured" no longer guesses
  "not mounted?".
- **No mount table** (not Linux, e.g. a developer's Mac): nothing can be said, so nothing is refused.

## Consequences
- Nothing to create, nothing to delete by accident; the actual fault (share not mounted) is checked directly.
- Which share is mounted (expected source or UUID) is not checked; it can be added later if "wrong location" matters.
- PennyWarden is unchanged; a separate PennyWarden issue can follow if this works well here.

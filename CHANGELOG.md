# Changelog

Each release has a `## <version> — unreleased` section until it ships; the GitHub release carries the publish date.
The first feature branch of a new release bumps `<VersionPrefix>` in `Directory.Build.props` and adds its section.

## 1.1.2 — unreleased

### Photo import across pages or sides (#78)
- The photo import form has a slot per photo: "Photo 1 (front)", "Photo 2 (back)", and "Add another photo" up to 4.
  Each slot shows a thumbnail with Move up and Clear, and on a phone offers the camera or the library. Photos are
  read in slot order, each labelled "Photo 1 of 2" and so on for the AI.
- The AI writes only the recipe that carries across the photos and ignores other recipes on the page, yields included.
- An optional "Recipe title" tells the AI which recipe to read when a page has more than one; it is also used by
  "Re-parse with AI". The source name still stays on the server.
- Handwritten amounts or changes beside a printed recipe go into Notes as "Handwritten:" lines; the printed amounts
  are the recipe, and review lists each handwritten line so the amounts can be checked against the photo.

### Edit recipe-card photos after saving (#79)
- The recipe editor's Photos panel has a "Recipe card photos" section: add a photo of the original card or page to any
  recipe (up to 4), move photos up or down, or remove one. The recipe page and the zip export follow the order.

## 1.1.1 — unreleased

### Step sections, step headings and emphasis (#72)
- `## Name` starts a section of steps with its own numbered list (`##Name` and `### Name` too); a line ending in a
  colon still works. The steps box now shows sections as `## Name` and numbers each section from 1.
- `**Heading:**` (bold with a colon) gives a step its heading. Bold without the colon, and any other `**bold**`,
  `*italic*` or `++underline++`, stays in the step and is shown that way on the recipe page, print and cook mode.
  The same rules apply to imports, so `1. **Preheat oven**` without a colon now imports as bold text.
- Ingredients: `## Name` starts a group too; the box shows groups as `## Name`.
- Editor: a toolbar above the steps (Section, Step heading, B, I, U; Ctrl/Cmd+B, I, U) and above the ingredients
  (Group heading), and Edit / Preview tabs for the steps. The boxes stay plain text; the buttons only type the markers.

### One-time review of saved steps (#73)
- On the first start after upgrading, recipes with a step that looks like a section name saved as a step (like
  “Rice” above its steps) are listed for Admins at /admin/step-review, with a notice on Admin and Manage. Nothing is
  changed automatically: open each one and add `##`, or press Done. Saving the recipe or Clear all also ends it, and
  the review does not run again.

## 1.1.0

### GitHub Issues (#50)
- Bug, Enhancement and Feature issue templates, type and area labels matching PennyWarden's, and a `Closes #` line in
  the pull request template. Branches are named after their issue (`feature/51-backup-mount-check`).

### Browse pager fixed (#69)
- **Next** on the recipe list, search results and tag pages now goes to page 2; before, `?page=2` showed page 1 again
  and the pager stayed on "Page 1 of 2". A page number past the end now shows the last page.

### Dependency updates (#60)
- Rolled up the open Dependabot updates: SkiaSharp 4.159.0, AngleSharp 1.11.0, HtmlSanitizer 11.0.74,
  System.CommandLine 2.0.16, Microsoft.Playwright 1.65.2, xunit.v3 4.0.4, astral-sh/setup-uv v10.4.2 and ruff 0.17
  (all MIT or Apache-2.0, as before).
- Later Dependabot updates (#67): HtmlSanitizer 11.0.88 with AngleSharp 1.11.1 (closes low-severity advisory
  GHSA-q3v9-qgg7-jg88, where a URL in imported CSS could skip the allowed-schemes check) and Microsoft.Playwright
  1.66.0 for the end-to-end tests (all MIT, as before).

### Source links open in a new tab (#58)
- The source link on a recipe's page and print page opens the original site in a new tab (BR-10).

### Backups: no more marker file (#51, ADR 0064)
- Backup folders no longer need the hidden `.recipewarden-backup-target` file. Before every backup, Test and Health
  check, the app asks Linux whether the folder is really on its share; if the share has dropped, the backup stops with
  "The backup folder is not mounted" instead of writing to this server's disk (FR-BKP-12). Existing marker files are
  ignored and can be deleted.
- A folder that is deliberately on this server's disk goes in the new `Backup:LocalFolders` list (then
  `sudo recipewarden apply-config`); it skips the mount check.
- `apply-config` lists each folder's share (e.g. `//nas/backups (cifs)`) and warns when one is not mounted. The Health
  page shows the share next to its free space, and "not mounted" instead of "could not be measured (not mounted?)".

### Import a recipe .zip with its images (#53, ADR 0063)
- The Import page accepts a RecipeWarden export `.zip` (one recipe or a bulk export, up to 50 MB and 25 recipes).
  Each recipe opens for review with its finish and step photos, and "Save the images from the zip with the recipe"
  keeps them; step photos follow their steps even if you add or reorder steps (FR-IMP-14).
- Import AI response accepts the same `.zip`, so a variant keeps the photos.
- Images the file names but the zip lacks (or that aren't JPEG, PNG or WebP) are listed as warnings; the recipe still
  imports. A plain `.md` export that names photos now says to import the `.zip` instead (BR-137).

### Fixed: CI security advisories (#54)
- Microsoft ASP.NET Core, EF Core and hosting packages 10.0.15 → 10.0.16 (Identity advisories GHSA-fq9x-gv3c-8fxr,
  GHSA-47j5-f64q-w7xc); Python worker `lxml-html-clean` 0.4.6 → 0.4.7 (CVE-2026-141555).

## 1.0.0

### Versions under one title, Makes on import, and the review bar (ADR 0062)
- A Markdown file with one title and versions under `## ` headings (an oil and a butter wing sauce) imports as one
  draft per version, "Title (Version)"; a batch section inside a version is folded into its notes (BR-133).
- Yields in loose words are read into Makes: "Approximately 1 1/2 cups of sauce" under a Yield heading is
  "about 1 1/2 cups" (BR-134).
- When an import does not say what it makes, Makes is prefilled with the ingredient estimate and saved as an estimate
  unless you change it (BR-135).
- The AI parser is asked for the stated yield and one recipe per version; re-parse keeps the matching version (BR-136).
- Review page: the Save draft / Publish bar stays inside the form, the empty "Import" box is gone, and "Discard this
  import" is in the bar (AC-144).

### Fixed: saving a recipe could fail on a busy server
- The ingredient parser's group-heading check let a regex timeout escape, so a save could return an error when the
  host (or CI runner) was busy. A timeout now reads the line as an ingredient, and the parser allows 2 s, as the
  allergen check does (BR-55).

### import-compare --url
- `recipewarden import-compare --url <address>` fetches a page (through the same checks as a URL import) and compares
  the normal reading with the site reader's, saving nothing; repeat `--url` for several. Pages that fail to import
  are never saved, so this is how to try them (AC-109). A page that cannot be fetched is reported with the reason.

### Site readers for web imports (M10, ADR 0059)
- When a page's recipe data (JSON-LD or microdata) is missing or incomplete, recipe-scrapers' reader for that site can
  read the same HTML; a complete reading replaces the .NET one (FR-IMP-12, BR-117). Off by default: turn it on under
  Admin → Health once `import-compare` shows a gain. Complete recipe data always wins (AC-111); the reader never
  fetches (AC-112); a worker failure keeps the normal reading (AC-131).
- The review page says how a web import was read ("Recipe data (JSON-LD)", "Site reader (recipe-scrapers)", …).

### Photo import with the AI parser (M8b, ADR 0058)
- Import a recipe from 1 to 4 photos (a handwritten card, a printed page) on **Manage → Import → From photos** when
  the AI parser is on and its model can read images. Photos are sent upright, at most 1568 px, as JPEG without
  location or camera details; the original upload is never sent or stored (FR-IMP-13, SEC-48).
- The review page shows the photos and lists what the model marked `[unclear]`; an unclear ingredient amount must be
  fixed before saving (BR-129). "Re-parse with AI" sends the kept photos again.
- "Save the card photo with the recipe" (ticked by default) keeps the photos as the recipe's card, shown under the
  source, public with a published recipe and included in the Markdown zip export (BR-131).
- Admin → AI parser: "This model can read images" and "Test image reading" (ADR 0058 D8).

### Release publishing (ADR 0061)
- A GitHub error while uploading no longer leaves a dev build stuck as a draft (the v1.0.0-dev.29 404): uploads are
  retried, a re-run finishes the draft, and file sizes are checked before publishing.
- Publishing a release now removes every dev build of that version and earlier ones (like PennyWarden).

### v1 polish (2026-11-25)
- The site has a tab icon, an Apple touch icon and app icons, and can be installed as an app: Chrome and Edge show
  "Install" in the address bar, phones offer "Add to home screen". The installed app is named from the site name and
  opens in its own window (UX-15, ADR 0060).
- Allergens: if checking an ingredient line ever takes too long, the recipe now shows "May contain" for every allergen
  instead of none, and the "free of" filter leaves it out until it is checked again (BR-55).
- Staples: kitchen locations can be added, renamed, reordered and removed on Manage → Staples (BR-49).
- My Kitchen: measuring cups, spoons and jugs can list their markings ("4 cups by 1/2", "1000 ml by 100",
  "1/8 to 1 cup by 1/8" for an adjustable cup); recipes use a mark when it saves a fill (BR-56). The page says one
  measure of each size is enough, and retiring the only measure of a size asks first (BR-57).
- Import review: when a recipe lists two versions of an ingredient group (a side-dish and a taco-topping sauce), pick
  the one to keep and drop the other, move it to the notes, or split into separate recipes (BR-132).

### Owner testing feedback (ADR 0055 to 0057)
- My Kitchen: the form shows only the fields for the chosen type, the scale's step is called "Resolution (smallest
  step)" with how to read it off the label ("1" means 1 g), and fields from another type are never saved (BR-120, BR-121).
- Scale suggestions are line by line: untick what you would rather measure with spoons; Save to recipe keeps those as
  written. Each ingredient also has "Auto / By weight / As written" in the editor, and small weights get a hint
  (BR-122, BR-123).
- Import: a file with one recipe at two batch sizes imports the base recipe once, with the other batch's differences in
  its notes ("Import it as its own recipe" undoes it). Variations stay separate. Markdown dividers, bulleted servings
  and times, bold step headings, italics and Nutrition tables are read properly; two versions of a sauce get a warning
  (BR-124 to BR-127).
- Shopping: staples a recipe needs wait under "Check before you buy" with Have it / Need it. New Staples page
  (Manage → Staples) and a "Check staples" walk-through to restock by kitchen location; open lists are not changed when
  the staples list changes (FR-SHOP-05, BR-43 to BR-48).
- Fix: a recipe page no longer fails if reading the pan from the steps times out.

### M9 Python adapters (ADR 0051 to 0054)
- Ubuntu 22.04 is no longer supported (ADR 0054): the installer warns on it and carries on; CI no longer tests it.
- The bundled nutrition data adds USDA Foundation Foods (2026-04) and FNDDS (2024-10) next to SR Legacy (ADR 0052):
  13,694 foods. Food search names each result's dataset, and the nutrition page lists every dataset in use. A full
  FNDDS download can be imported like the others.
- Nutrition: "Suggest matches" on the unmatched-ingredient report looks each ingredient up in the bundled USDA data
  on this server and shows a suggested food with how sure it is; "Use" maps it, "Dismiss" hides it (FR-NUT-07).
- Import review: a line the second parser reads differently is marked "Second reading" with its reading; your text is
  never changed (FR-IMP-11).
- Without the Python worker (turned off, missing or failing) both work as before (BR-119).
- Health page: a "Python worker" section shows its state, libraries and last self-test, with "Run the Python
  self-test" and an Admin switch to turn Python features off (FR-OPS-06). The self-test also runs at start-up.
- `sudo recipewarden python-selftest` checks the bundled worker from the shell; the installer tests run it after
  install, upgrade and rollback (AC-107).
- `sudo recipewarden import-compare` re-reads your saved URL imports (kept 30 days) with the built-in extractor and with
  site-specific readers, and says whether M10 would help. It reads only (AC-109).

### Fixes
- Restore no longer fails with "database is locked" when another connection holds a lock on the database for a
  moment; the copy waits up to 30 s for it (FR-BKP-01). This was also the intermittent CI failure in the backup tests.

### Ounces on liquids (BR-115, ADR 0049)
- "24 oz chicken broth" now converts and scales as fluid ounces (24 fl oz, 710 ml), not 1½ lb or grams. This applies
  to broth, milk, cream, wine, juice and other water-like liquids; honey, syrups, solids and unmatched lines keep
  weight. A line shown at 1x as written is unchanged. The container yield estimate uses the same rule.

### Reader mode, try 2 (UX-14, ADR 0048 amendment 1)
- Each ingredient line is now a paragraph, and recipe pages say they are articles (`og:type`, title and a
  plain-text description in the page head), like recipe sites where Safari Reader works. Nothing changes on screen.
- Recipe pages carry the recipe as schema.org JSON-LD data, as recipe sites do (ADR 0050, for owner review).
- The JSON-LD now has what Safari's HomeView and Google ask for: servings ("4 servings"), the whole description, full
  image addresses (step photos too), named step sections, category and cuisine from tags, a page address, the date
  last changed, a total time (prep + cook when no total was typed), and calories when the estimate is complete
  (ADR 0050 amendment 1).

### UI polish (owner feedback on the dev build)
- The scale box's "More scaling options" is closed on every page load; its summary names the options in use
  (for example "Units: US").
- A converted ingredient line now says what was written under it ("Written: 24 oz. chicken broth") with an accent
  edge, instead of a dot that looked like a second bullet and a tooltip phones cannot show (UX-06).
- The recipe editor explains ingredient groups with an example.
- Browser reader mode (Safari Reader, Chrome Reading mode, Firefox Reader View) now works on a recipe and shows the
  description, ingredients, steps and notes without the page's buttons (UX-14, ADR 0048). Recipes are also marked
  as schema.org Recipes. Test-only addition: Mozilla Readability 0.6.0 (Apache-2.0).

### UI alignment with PennyWarden (ADR 0047)
- New look: one design system (colour tokens in both themes, one control height, cards on a tinted background, filled
  pills, original line icons) written down in `docs/ui-standards.md` (UX-13).
- App shell: side navigation with icons on desktop, an icon rail on tablets, a bottom tab bar on phones; Manage and
  Admin get section tabs. Controls are 36 px with a mouse and 44 px on touch screens (UX-02).
- Home, Browse and Search: photo-first recipe cards (compact rows on phones); card summaries are plain text, not
  Markdown. Manage overview as tiles; Admin overview as cards; sign-in in a centred card.
- Recipe page: photo beside the description and stat tiles; Cook mode, Print, an Export menu and I made this in one
  row. The scale box shows 0.5x, 1x, 2x, 3x and "Make this my default"; "More scaling options" opens the rest, one
  per line (owner feedback).
- Ingredients typed or imported with their own bullet no longer show two bullets; "((…))" shows as "(…)".
- Checkboxes are normal size; the recipe editor's tags are a dropdown multi-select showing the chosen tags as chips;
  Save draft and Publish stay in view while editing.
- Fixed two pages wider than a phone screen (Manage → Tags, Admin → Settings). New browser test checks the main
  screens fit a phone and a desktop in both themes and can save screenshots for review.

### M8 Hardening and v1.0
- Fixed: the ingredient preview on the import review page failed (500) because it could not find the editor's
  partial; the units list on a recipe now submits reliably right after scaling (it could be ignored until htmx had
  processed the swapped-in toolbar, which also made a browser test flaky in CI).
- Installer fix (found on the test host with dev.17): the SEC-60 nftables rule dropped this host's own connections
  to its LAN bind address, so the installer's health check failed and every upgrade on a LAN-bound host rolled back.
  The rule now accepts traffic arriving on `lo` before the drop; a systemd installer test covers a LAN-bound upgrade.
- Version bumped to 1.0.0 (ADR 0046).
- Installer upgrade fixes (found on the test host): an older release's CLI without `backup` is now detected (its
  `backup --help` exits 0 with the general help), so the pre-upgrade step no longer prints an error; upgrades read
  the tunnel proxy and allowed IPs from `network.json`, so the summary names the proxy and the SEC-60 firewall rule
  is added for hosts installed before M7; an earlier `--no-firewall` is remembered.
- ADRs 0042 to 0046 (decisions made while the owner was away, for review).
- Optional AI parser, off by default (FR-IMP-09/10, ADR 0042): Claude API or an OpenAI-compatible endpoint (e.g. a
  local Ollama); used automatically for hard imports and on demand with "Re-parse with AI"; results always reviewed
  and marked; usage log, monthly total, token cap and Test connection at `/admin/ai` (AC-17, AC-18).
- AI suggestions for unmatched nutrition ingredients, chosen only from local foods and confirmed by an Editor (FR-NUT-06).
- Two-factor sign-in with an authenticator app and recovery codes; Admins are prompted; an Admin can turn it off for
  someone who lost their codes (SEC-04, AC-73).
- `/account/password`; common-password list; "remember me" with a 30-day cap; sign-in limit 10/min per IP
  (SEC-01, SEC-03, SEC-63; ADR 0043).
- Home page recommendations: in season, favorites, not cooked lately (FR-HOME-02, ADR 0044).
- Faster search with many recipes: p95 ≈ 30 ms at 5,000 recipes on 2 vCPU (was 226 ms) (AC-95).
- Security pass: tests for SEC-20/22/24/31/53/62/70/80–84; fixed `/admin` writing to the database on first view.
- Accessibility scan of 23 pages in both themes, focus visibility and the theme's first paint (AC-96, AC-61; ADR 0045).
- New packages: QRCoder 1.9.0 (MIT), Microsoft.AspNetCore.DataProtection 10.0.15 (MIT). Bundled data: common
  passwords from SecLists (MIT). Migration `M8_AiParser`.

## 0.7.0 — unreleased

### M7 Operations
- Version bumped to 0.7.0 (docs/branching.md).
- ADRs 0037 to 0041 (decisions made while the owner was away, for review).
- Backups (FR-BKP-01 to 05): back up now, schedules (daily, weekly or cron) to allowed folders, grandfather-father-son
  retention that only touches the schedule's own archives, run history with download and delete, failure banner and
  retries after 1, 2, 4 … hours (AC-80, AC-81, AC-87 to 89).
- Encrypted backups with a one-time recovery kit (FR-BKP-15, ADR 0039); Data Protection keys included (ADR 0038).
- Restore from a listed or uploaded archive with a validation report and the word RESTORE, maintenance page,
  pre-restore backup and rollback on failure (FR-BKP-04, AC-82); `sudo recipewarden restore` (AC-85);
  `install.sh --restore` for moving hosts (AC-83); first-run `/setup` with a one-time token (AC-84).
- Audit log of every write with user, time and IP, and `/admin/audit` (FR-ADM-01, AC-74).
- `/admin/users` (create, roles, lock, password, delete; the last Admin is protected, AC-72), `/admin/settings`
  (site name, disk thresholds, webhook), `/admin` dashboard, `/admin/nutrition-data` upload.
- Health and capacity (FR-OPS-02 to 05): `/admin/health` with storage by category, 90-day chart, days-until-full,
  integrity check, compact and purge; Admin banners; `/health/ready`; status-change webhook; `recipewarden health`.
- Installer: full pre-upgrade backup, setup token, host firewall rule for LAN binds (SEC-60), `--restore-kit`.
- New CLI commands: `backup`, `restore`, `setup-token`. New package: Cronos (MIT). Migration `M7_Operations`.

## 0.6.0 — unreleased

### M6 Nutrition and allergens
- Version bumped to 0.6.0 (docs/branching.md).
- ADRs 0034 to 0036 (owner chose the recommendations; details for review).
- Bundled USDA SR Legacy nutrient data (7,793 foods), applied once at startup; no network (D-06).
- Nutrition per serving on the recipe page: calculated (with % matched, "partial" below 70%), imported from the
  page or recipe-md, or entered by hand (FR-NUT-01/02, AC-55).
- Allergen badges (9 US majors + gluten) detected from ingredients, with editor overrides that survive edits, and a
  "free of" filter on the recipe list and search (FR-ALG-01 to 03, BR-53, AC-56).
- `/manage/nutrition`: unmatched-ingredient report, mapping by search, foods from package labels (FR-NUT-03/04, AC-57).
- `recipewarden nutrition-import <zip>` applies a newer USDA dataset and keeps mappings (FR-NUT-05, AC-58).
- Exports include allergens and the nutrition panel; pasted recipe-md keeps every field.
- Migration `M6_Nutrition`.

## 0.5.0 — unreleased

### M5 Output
- Version bumped to 0.5.0 (docs/branching.md).
- ADRs 0027 to 0031 (owner decisions) and 0032 (smaller decisions made while the owner was away, for review).
- Shopping lists (FR-SHOP-01 to 04, AC-50, AC-51): named lists, recipes added at the shown scale, manual items,
  merging with unit conversion and package counts ("1¼ cups (2½ sticks)"), store sections, pantry staples,
  anonymous check-off with antiforgery and a per-IP limit, finished lists removed after 15 minutes with Undo,
  remembered names for "Start again"; print, text and Markdown.
- Seed `shopping-v1`: store sections, starter pantry and package sizes; editable on `/manage/conversions`.
- Print layout (FR-EXP-01, AC-24): one Letter page for a 15-ingredient, 10-step recipe at the view's scale and units.
- Markdown export (FR-EXP-02/03, AC-25): `export.md`, `export.zip` with images, bulk zips for all recipes or a collection.
- Cook mode (FR-VIEW-02, AC-23): ticks kept on the device, screen kept awake, timers from step text.
- Migration `M5_Output`.

### M5b AI exchange
- ADR 0033 (scope and flow, for owner review); FR-EXP-08 deferred.
- Export for AI for a recipe, a collection or all recipes: goal picker, details, constraints, My Kitchen, editable
  preview with Copy and Download (FR-EXP-04, FR-EXP-07, AC-26, AC-28, AC-29).
- Import AI response: paste or upload a reply, review the changes and a diff, save as a draft variant, publish it, or
  replace the original; the original's credit is kept (FR-EXP-05, AC-27, BR-92, BR-93).
- `/docs/recipe-md.schema.json` (FR-EXP-06); recipe pages link variants and their parent.

## 0.4.0 — unreleased

### M4 Import
- Version bumped to 0.4.0 (docs/branching.md).
- Import from a web address: schema.org JSON-LD, microdata or headings; credit kept and locked; optional copy of the finished-dish image (FR-IMP-01..03, AC-10..12; ADR 0024).
- SafeFetcher: DNS vetted before connecting, no home-network or metadata addresses, redirects re-checked, 10 s and 5 MB caps; 20 URL imports an hour (SEC-40..43, AC-13).
- When a site blocks importing, paste the page text or saved HTML instead (ADR 0024).
- Import files: recipe-md v1, Markdown, .txt, Word .docx and text PDFs, several recipes per file; macro, legacy, encrypted, scanned and oversized files refused (FR-IMP-04/05, AC-14, AC-15).
- Review page: the editor form filled from the import, with warnings and a possible-duplicate choice (FR-IMP-06/07, AC-16; ADR 0025). Imports kept 30 days (FR-IMP-08).
- Photos: finished-dish and step photos, re-encoded as WebP without location data, with thumbnails; published recipes' photos are public, drafts' are not (FR-REC-01, SEC-52; ADR 0022, ADR 0023). "With a photo" filter on browse.
- AI parser moved to M8 (ADR 0026). Spec v0.13; ADRs 0022–0026.

## 0.3.0 — unreleased

### M3 Kitchen
- Version bumped to 0.3.0 (docs/branching.md).
- My Kitchen (`/manage/kitchen`): measuring spoons and cups, scales, containers, pans and appliances; presets; retire and restore; versioned inventory with snapshots; standard US set seeded (FR-TOOL-01..03, BR-30, BR-33, AC-40).
- Display planner: amounts shown as fills of your spoons and cups, e.g. "1 cup + 2 Tbsp", with an explanation tooltip (FR-MEAS-02, BR-21, BR-24, AC-32).
- Weight first with a scale for precision recipes and dry foods; new `Food.Form` field on Conversions (BR-22, AC-33).
- Suggestions without writes on view: a new scale offers weights; Show me, Dismiss, Save to recipe (FR-TOOL-04/05, BR-31, BR-32, AC-41, AC-42; ADR 0017).
- Container scaling: fit to a container or several, fill %, how many; recipe yield estimated, entered or measured with "I made this" (FR-SCL-04..06, BR-110..114, AC-37..39).
- Pan field (prefilled from the steps) and pan alternatives when scaling (FR-MEAS-07, BR-29).
- Spec v0.12; ADRs 0017–0021.

## 0.2.0 — unreleased

### M2 Measurement
- Recipe toolbar: scale presets (0.5x–3x), custom factor (0.1x–100x), target servings, scale from what you have
  ("3 lb chicken"), and units (as written, US, metric, weight). Scaling is in the URL, so a scaled view can be shared;
  the saved recipe never changes (FR-SCL-01 to 03, ADR 0014).
- Measurement engine in Core: unit choice with escalation (16 Tbsp → 1 cup), kitchen fractions, volume↔weight with
  densities (no density, no guess), pinch/dash counts, cooked-to-raw estimates as a range with their basis, eggs to
  the nearest half (yolk or beaten egg by the baking/precision flag), cans as "+ about ⅓ more", °F/°C in steps.
- Ingredient catalogue seeded from USDA public-domain data (166 foods, 7 cooking yields); ingredients linked to
  foods on save and at startup (ADR 0013). `/manage/conversions` edits densities, aliases, vague amounts and yields.
- Default units and scale per reader (cookie) or per account (`/account/preferences`) (FR-UI-02).
- Editor: tag picker grouped by type (ADR 0016); numbered steps keep their continuation lines and can have a heading
  (`1. **Preheat oven**`), with no literal asterisks (ADR 0015).
- Moved to M3 with the kitchen inventory: display planner tool combinations, container scaling, pan sizes (ADR 0012).
- Version bumped to 0.2.0 (docs/branching.md).

## 0.1.0 — unreleased

### M0 Foundations
- Solution layout, central package management, analyzers with warnings as errors, banned raw-SQL/`Html.Raw` APIs.
- Web app: global layout, light/dark/system theme (FR-UI-01), `/health`, security headers and CSP (SEC-23, SEC-62),
  Identity with Admin/Editor roles and a deny-by-default fallback policy (SEC-10, SEC-11), endpoint auth matrix (AC-70),
  trusted-proxy and source-IP checks for the Cloudflare Tunnel (SEC-60, SEC-61).
- CLI: `admin create`, `health`, `apply-config` (FR-BKP-09, AC-86).
- Installer skeleton with preflight checks (AC-91) and container tests; hardened systemd unit.
- CI with coverage, vulnerable-package and secret-scan gates; Dependabot.
- Branch flow `feature/*` → `develop` → `main` with development builds as GitHub pre-releases (ADR 0004).
- Tests run in parallel (projects at once, classes on every core, database migrated once per test process);
  CI jobs side by side behind one required check, `test` (ADR 0006, docs/testing.md).
- One-command install and upgrade: `curl … | sudo bash` with checksum check, automatic rollback, settings in
  `/etc/recipewarden` and network settings in `network.json` (ADR 0007, docs/install.md).
- Ubuntu 26.04 LTS supported by the installer and tested in CI (NFR-02).
- Public repository; server downloads and docs use plain `curl`, never the GitHub CLI (ADR 0005).

### M1 Recipes
- Traceability synced with the project copy: M0 marked done with its deployment check; AC-72 overposting carried into M1.
- Scope decisions: recipe slugs follow the title with redirects from old slugs (ADR 0008); M1 is text only, images move to M4 and the "free of" filter to M6 (ADR 0009). Spec v0.8.
- Core rules for recipes (publish/draft, slugs with redirects, servings, trash, edit-conflict diff, source credit), tag and collection names, and safe search queries (SEC-21). Search input with unpaired UTF-16 surrogates no longer causes an error.
- Ingredient lines are split into amount (fractions, ranges, ½), unit, ingredient, preparation and notes, keeping the original text; doubtful lines are flagged for review (FR-REC-03).
- Recipes can be added, edited, published or kept as drafts, deleted to a 30-day trash and restored (FR-REC-01/02/04).
- Reading view with ingredient groups, step sections, fractions as ½ and source credit; old links redirect after a rename (FR-VIEW-01, BR-02).
- Full-text search and browsing with tag, collection, time and rating filters (FR-SRCH-01/02).
- Tags and collections, with management pages for editors (FR-ORG-01/02).
- Security: search and write rate limits (SEC-63); safe Markdown (SEC-22); every form carries an antiforgery token, including sign-out (SEC-30).
- Browser tests for adding and reading a recipe run in CI (Playwright).
- Servings and times accept ranges ("6-8", "20-25 min") and hours ("1 hr 15 min", "1-1.5 hours"); "Ready in" filters on the longer end (ADR 0010).
- Built-in tags for meals, courses, seasons, methods and diets, including "Homemade Ingredient"; your own tags with the same names are kept (ADR 0011).

### Fixes
- `recipewarden admin create` and the installer check the email before asking for a password: an invalid address
  (e.g. `name@#example.com`) or one that already has an account is refused straight away with the reason (AC-100).

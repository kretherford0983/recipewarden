# RecipeWarden — Specification v0.38

Version 0.38 · 2026-12-19

## 1. Overview

A self-hosted, single-household recipe manager, RecipeWarden, built on .NET 10 / C# and SQLite. It runs as a systemd service on a headless Linux server, and it is reached securely over a Cloudflare Tunnel. Cloudflare Access limits the site to the household, and reading needs no app sign-in; adding, editing and deleting require sign-in.

**Working name:** RecipeWarden (D-01).

### 1.1 Goals

1. Bring recipes in from anywhere — typed in, imported from a URL, or uploaded as Markdown, Word (.docx) or PDF — and normalize them into one structured format.
2. Make recipes easy to cook from: scaling, conversions to measures the household can actually make with the tools it owns, cook mode, printing.
3. Keep the collection organized and findable: tags, custom lists (collections), full-text search, a useful home page.
4. Be safe to expose on the internet: secure by default, hardened service, tested every build.
5. Be easy to own: one-command install and upgrade, scheduled backups with retention, one-click restore.

### 1.2 Non-goals (v1)

- Multi-tenant or public sign-up. There is one household; accounts are created by an admin.
- Native mobile apps. The site is responsive and installable as a PWA-lite (home-screen icon) only.
- Meal planning calendars, pantry inventory tracking and grocery delivery integrations (candidates for v2).
- OCR of scanned/image-only PDFs (text-based PDFs only in v1; see D-07). Photos can be imported through the AI parser (D-13); local OCR stays a v2 item.

### 1.3 Glossary

| Term | Meaning |
| --- | --- |
| Canonical recipe | The unified internal structure every recipe is converted to on import or entry. |
| Kitchen inventory | The user-maintained list of measuring tools, scales, thermometers and appliances on hand. |
| Inventory version | A counter that increments whenever the kitchen inventory changes; used to detect new tool suggestions. |
| Vague quantity | A non-numeric amount such as pinch, dash, smidgen, "to taste", "a handful". |
| Yield conversion | Mapping between a prepared state and a purchase state, e.g. cooked shredded chicken → raw boneless chicken. |
| Display plan | The per-ingredient decision of which unit and which tool to show after scaling and conversion. |
| Collection | A user-curated, named list of recipes ("Weeknight", "Holiday baking"). |
| Variant | A saved copy of a recipe derived from another (e.g. a saved 2x version), linked to its parent. |

## 2. Decisions

All twelve decisions were settled on 2026-11-17, and the spec reflects them. Any change goes through an ADR in docs/adr/.

| ID | Decision | Outcome |
| --- | --- | --- |
| D-01 | Product name | RecipeWarden. Code namespace `RecipeWarden.*`; service, user, CLI and paths `recipewarden`. |
| D-02 | Read exposure | Cloudflare Access limits the whole site to household emails; the app itself needs no sign-in to read (SEC-64). |
| D-03 | UI framework | Razor Pages + htmx. |
| D-04 | Accounts | Admin + Editor roles; Admin creates accounts; no self sign-up. |
| D-05 | Deployment style | Self-contained linux-x64 build (arm64 Should); installer installs OS packages only. |
| D-06 | Nutrition data | Bundled USDA FoodData Central dataset (SR Legacy 2018-04 in M6, ADR 0034), fully offline. Gaps are filled by the unmatched-ingredient report and mapping, custom foods from package labels, and dataset refresh (FR-NUT-03 to 05). No online lookup. |
| D-07 | Scanned PDFs | Text PDFs only in v1; OCR later. |
| D-08 | AI-assisted parsing | Optional AI parser in v1, off by default: Claude API or any OpenAI-compatible endpoint, including a local model (FR-IMP-09/10, SEC-44 to 47). |
| D-09 | Default unit system | US customary with per-user override; weights offered when a scale is in inventory. |
| D-10 | Shopping lists | Editors create, fill and delete lists; anyone on the site can view and check items off (one anonymous write with antiforgery and its own rate limit, ADR 0028). A list is removed 15 minutes after its last item is ticked; its name is remembered for "Start again". |
| D-11 | Image library | SkiaSharp (MIT). |
| D-12 | Backup destinations | PennyWarden model: the server owner mounts storage and lists allowed folders in config; `recipewarden apply-config` opens them in the service sandbox; each schedule writes to one listed folder (e.g. daily to local disk, weekly to the NAS share). Off-site copies happen outside the app (FR-BKP-08 to 15). |
| D-13 | Photo import | Photos (recipe cards, printed pages) are read by the AI parser's vision model when the AI parser is on and its model can read images; no local OCR in v1 (ADR 0058). |

PennyWarden's backup-destination requirements are adopted (sections 3.11, 4.7, 9.6). If other PennyWarden specs (installer, auth, logging) are added to the project, this spec defers to them where they overlap, unless a rule here is stricter.

## 3. Requirements

Requirements carry stable IDs (FR = functional, NFR = non-functional) used by the traceability matrix, tests and commit messages. Priority uses MoSCoW: M = Must (v1), S = Should (v1 if time allows), C = Could (later).

### 3.1 Recipe content (REC)

| ID | Requirement | Pri |
| --- | --- | --- |
| FR-REC-01 | Store per recipe: title, description, tags, finish image, ingredients (optionally in named groups), ordered steps with optional step images, nutrition, allergen alerts, servings/yield, prep/cook/total time, notes, source attribution. | M |
| FR-REC-02 | Create, edit and delete recipes through a web form, with drag-to-reorder for ingredients and steps. | M |
| FR-REC-03 | Parse each typed ingredient line ("1 1/2 cups flour, sifted") into quantity, range, unit, ingredient, preparation and optional flag, while keeping the original text. | M |
| FR-REC-04 | Deleted recipes go to a trash and can be restored for 30 days before purge. | S |
| FR-REC-05 | Save a scaled or edited copy as a variant linked to its parent. | S |
| FR-REC-06 | Mark a recipe as baking/precision so conversions and rounding use tighter tolerances. | M |
| FR-REC-07 | Track last cooked date and a personal rating (1–5) and notes per recipe. | S |

### 3.2 Import (IMP)

| ID | Requirement | Pri |
| --- | --- | --- |
| FR-IMP-01 | Import from a URL: read schema.org Recipe JSON-LD first, then microdata, then a heuristic HTML fallback. | M |
| FR-IMP-02 | On URL import, offer an opt-in checkbox to copy the source's finish image. | M |
| FR-IMP-03 | Every imported public recipe stores source name, author (if given), URL and import date, and displays credit with a direct link. | M |
| FR-IMP-04 | Import from structured Markdown in the app's defined format (recipe-md v1, section 9.7), and from loosely structured Markdown by heading detection; several recipes per file, and several versions of one recipe under one title (BR-133). | M |
| FR-IMP-05 | Import from Word .docx (headings/lists detected) and text-based PDF. | M |
| FR-IMP-06 | Every import goes through a review screen showing parsed fields, warnings and low-confidence lines before saving. | M |
| FR-IMP-07 | Detect likely duplicates (same source URL, or same normalized title + ingredient overlap above 80%) and offer open existing / save anyway. | S |
| FR-IMP-08 | Keep the raw import payload for 30 days to allow re-parsing after parser fixes. | C |
| FR-IMP-09 | Optional AI parser (D-08), off by default and enabled by an Admin: provider Claude API or any OpenAI-compatible endpoint (including a local model such as Ollama or LM Studio), model name and API key. Used automatically when the rules-based parse finds no structure or many low-confidence lines (e.g. blog prose, messy PDFs), or on demand with "Re-parse with AI" on the review screen. Output must validate as recipe-md v1 and always goes to review, with AI-parsed fields marked. | M |
| FR-IMP-10 | AI usage visibility: a log of each call (provider, model, tokens in/out, duration, result), a monthly token total on the admin dashboard, a "Test connection" button, and an optional monthly token cap after which AI parsing pauses and the rules-based parser is used. | S |
| FR-IMP-11 | Second opinion on imported ingredients (ADR 0051): when the Python worker is available, each imported ingredient line is also read by the NLP parser; lines where the readings disagree on quantity, unit or food (BR-118) are marked on the review page with the other reading. The imported text is never changed automatically. | S |
| FR-IMP-12 | (M10, ADR 0059) Site-specific extraction: for a URL whose host has a site-specific scraper, the scraper's reading is used when the JSON-LD/microdata reading is missing or incomplete (BR-117), while an Admin has site readers turned on (off by default); the review page names the method. | C |
| FR-IMP-13 | (M8b, ADR 0058; ADR 0067) Import from 1 to 4 photos (JPEG, PNG, WebP) through the AI parser (D-13): offered only when the AI parser is on and its model is marked as image-capable; one photo per numbered slot, so a card's front and back or a recipe across two book pages is read as one recipe, with an optional recipe title as a hint; photos are re-encoded without metadata before sending; the result validates as recipe-md v1 and goes to review with the photos shown; the photos can be kept with the recipe as recipe-card images (kept by default), which the recipe editor can add to, reorder and remove (BR-145). | S |
| FR-IMP-14 | (ADR 0063, #53) Import a recipe .zip — what the exporter writes (FR-EXP-02/03): recipe-md files with their `images/` — on the Import page (each recipe a draft to review, at most 25 per zip) and on Import AI response (saved as the variant, or the replaced original); the finish and step images it names are shown on review and saved with the recipe when ticked (ticked by default). | S |

### 3.3 Organization and search (ORG / SRCH)

| ID | Requirement | Pri |
| --- | --- | --- |
| FR-ORG-01 | Tags are free-form but de-duplicated case-insensitively; tags can be typed (Meal, Course, Season, Method, Cuisine, Diet) for grouped filtering. A built-in set (ADR 0011) is seeded once, including "Homemade Ingredient" for recipes made to be used in other recipes; editors can rename, delete or add tags. | M |
| FR-ORG-02 | Custom lists (collections) can be created, ordered and populated by editors; visible to all readers. | M |
| FR-SRCH-01 | Full-text search across title, description, ingredients, steps, tags and notes with ranked results. | M |
| FR-SRCH-02 | Filters: tags, collection, max total time (the high end of a time range must fit, ADR 0010), "free of" allergens, has image, rating; sort by relevance, newest, title, last cooked. | M |
| FR-SRCH-03 | Search "by ingredients on hand": rank recipes by how many listed ingredients they use. | S |

### 3.4 Display, print and export (VIEW / EXP)

| ID | Requirement | Pri |
| --- | --- | --- |
| FR-VIEW-01 | Reading view: image, meta, allergen badges, ingredients, steps, nutrition, source credit. | M |
| FR-VIEW-02 | Cook mode: large type, tap-to-check ingredients and steps, keeps the screen awake (Wake Lock API), tap-to-start timers detected in step text. | S |
| FR-EXP-01 | Print layout: one column, ingredients before steps, no navigation, fits on as few pages as possible, prints current scale and unit choices, prints source credit and URL. | M |
| FR-EXP-02 | Export a recipe to the defined Markdown format (YAML front matter + fixed sections); images exported alongside in a .zip when chosen. | M |
| FR-EXP-03 | Bulk export of all recipes (or a collection) to a .zip of Markdown files + images. | S |
| FR-EXP-04 | "Export for AI" for one recipe, a collection or all recipes: one Markdown file (download or copy to clipboard) containing an instruction header that explains recipe-md v1 and asks the AI to reply in the same format, a chosen goal (improve flavour, healthier, cheaper, adapt to my tools, make-ahead/freezer, clarify steps, or custom text), optionally the kitchen inventory and unit preferences, then the recipe(s) in recipe-md v1. | C |
| FR-EXP-05 | "Import AI response": paste or upload the AI's reply; the app extracts recipe-md blocks, validates them, shows a field-by-field diff against the original, and saves as a linked variant (default) or, for Editors, as an update to the original. | M |
| FR-EXP-06 | Publish a JSON Schema for recipe-md v1 front matter at /docs/recipe-md.schema.json so AI agents and tools can validate their output. | S |
| FR-EXP-07 | Prompt builder in Export for AI: an optional "Why are you taking this to AI?" step where the user picks one or more goals from the catalogue (section 4.9), fills each goal's details (e.g. which flavour to reduce, which component to increase and by how much), adds what happened last time and any constraints, and gets a suggested prompt in an editable preview. Copy options: prompt only, or prompt + recipe file. | C |
| FR-EXP-08 | Editors can edit the built-in goal templates and save custom ones; each recipe keeps a history of prompts generated for it, so a past prompt can be reused or refined. Deferred (ADR 0033): templates are built in for now. | C |

### 3.5 Scaling and measurement intelligence (SCL / MEAS)

| ID | Requirement | Pri |
| --- | --- | --- |
| FR-SCL-01 | Scale presets 0.5x, 1x, 1.5x, 2x, 3x, plus custom factor (0.1x–100x) and "target servings". | M |
| FR-SCL-02 | Scale from one ingredient ("I have 3 lb chicken") to derive the factor. | S |
| FR-SCL-03 | Scaling never changes the stored recipe; it changes the view, print and export only. | M |
| FR-MEAS-01 | Convert between volume, weight and count units using unit factors plus a per-ingredient density table. | M |
| FR-MEAS-02 | Round every scaled amount to a measure makeable with the tools in the kitchen inventory, e.g. 0.6 cup → "1/2 cup + 1 1/2 Tbsp", or 113 g on a 1 g scale. | M |
| FR-MEAS-03 | Resolve vague quantities to an approximate amount (pinch ≈ 1/16 tsp, dash ≈ 1/8 tsp, smidgen ≈ 1/32 tsp) and show the nearest available tool; amounts below the smallest tool scale as "pinch" counts. | M |
| FR-MEAS-04 | Resolve prepared-state ingredients to purchase state using yield conversions, e.g. "4 cups cooked shredded chicken → about 1 3/4–2 lb raw boneless chicken", shown as a helper note. | M |
| FR-MEAS-05 | Users can view and edit densities, vague-quantity values and yield conversions. | S |
| FR-MEAS-06 | Count items scale sensibly: eggs round to whole or half with a note ("2 eggs + 1 yolk"); cans and packages show "1 can (15 oz) + about 1/3 more". | M |
| FR-MEAS-07 | Temperatures display in °F or °C by preference; pan sizes suggest alternatives when scaled (area-based). | S |
| FR-SCL-04 | Scale to fit a container: pick a container from My Kitchen (e.g. 16 oz squeeze bottle) or type a capacity, and the app derives the factor so the finished recipe fills it, allowing for headspace (fill %). Shows the factor, expected fill ("about 14.4 of 16 fl oz") and the scaled ingredients. | M |
| FR-SCL-05 | Multiple containers and the reverse question: "fill 3 bottles" sets the factor for all three; "how many will this make?" shows container count at the current scale ("1 full bottle + about 2/3 of another"). | M |
| FR-SCL-06 | Recipes store a finished yield amount (volume or weight) with its source: measured, entered or estimated. After cooking, the app asks "How much did it make?" so container scaling gets more accurate over time. | M |

### 3.6 Kitchen inventory (TOOL)

| ID | Requirement | Pri |
| --- | --- | --- |
| FR-TOOL-01 | Maintain a kitchen inventory: measuring spoons and cups (each size), liquid measures, scales (units supported and resolution), thermometers, appliances, pans (size), and storage/serving containers (squeeze bottles, jars, tubs, freezer containers) with capacity, default fill % and how many are owned. | M |
| FR-TOOL-02 | Add, edit, retire and re-activate tools at any time; retired tools are kept for history. | M |
| FR-TOOL-03 | All display plans (FR-MEAS-02) use only active tools. | M |
| FR-TOOL-04 | When a recipe is opened and the inventory has changed since that recipe last evaluated suggestions, show applicable suggestions (e.g. "You now have a scale — show flour by weight?", "New 1/8 tsp spoon replaces 'scant 1/4 tsp'", "Instant Pot added — pressure-cook variation available"). | M |
| FR-TOOL-05 | Suggestions can be applied (to the view, or saved to the recipe by an editor) or dismissed per recipe, and a scale suggestion line by line: ticked ingredients are weighed, unticked ones stay as written (BR-122). Dismissed suggestions do not return unless the inventory changes again in a way that creates a new suggestion. | M |

### 3.7 Shopping list (SHOP)

| ID | Requirement | Pri |
| --- | --- | --- |
| FR-SHOP-01 | Create a shopping list from one or more recipes at chosen scales. | M |
| FR-SHOP-02 | Merge like ingredients across recipes with unit conversion (1 cup + 4 Tbsp butter → 1 1/4 cups / 10 oz); use purchase state from yield conversions. | M |
| FR-SHOP-03 | Group items by store section; manual items can be added; items can be checked off; pantry staples needed by recipes are not added to the main list but shown under **Check before you buy** with the amount needed and the recipes; each can be marked **Have it** or **Need it** (BR-43, BR-44). | M |
| FR-SHOP-04 | Print a shopping list and export it as plain text/Markdown. | S |
| FR-SHOP-05 | Editors keep the household staples list (catalogue foods or household items, each with a kitchen location, an optional usual amount and store section). **Check staples** on a list, or "Start with a staples check" for a new one, walks through the recipe staples first, then every other staple by location; ticked ones go on the list as restock items (BR-45 to BR-47, ADR 0057). | S |

### 3.8 Nutrition and allergens (NUT / ALG)

| ID | Requirement | Pri |
| --- | --- | --- |
| FR-NUT-01 | Show per-serving nutrition (calories, fat, saturated fat, cholesterol, sodium, carbohydrate, fibre, sugar, protein) labelled with its source: imported, calculated or manual. | M |
| FR-NUT-02 | Calculated nutrition shows a completeness % (share of ingredients matched) and is recalculated when ingredients change. | M |
| FR-ALG-01 | Detect the nine major US allergens (milk, egg, fish, crustacean shellfish, tree nuts, peanuts, wheat, soy, sesame) plus gluten from ingredients, and show badges. | M |
| FR-ALG-02 | Editors can add or override allergen flags; overrides are marked as manual. | M |
| FR-ALG-03 | Show a standing disclaimer that allergen and nutrition data are estimates. | M |
| FR-NUT-03 | Unmatched-ingredient report: lists ingredients with no nutrient mapping, ranked by how many recipes use them; an Editor maps each to a food in the bundled USDA data by search (e.g. "gochujang" → hot chile paste). A mapping applies to every recipe using that ingredient and triggers recalculation. | M |
| FR-NUT-04 | Custom foods from a package label: enter serving size (g or ml) and the Nutrition Facts values; the app stores them per 100 g as a local food that can be mapped like any USDA food. | M |
| FR-NUT-05 | Dataset refresh: each release ships the current USDA snapshot; an Admin can also import a newer USDA FoodData Central download file (uploaded, never fetched by the app). Mappings are kept by USDA id; foods removed from the new dataset are flagged for re-mapping. | M |
| FR-NUT-06 | When the AI parser is enabled, it can suggest mappings for unmatched ingredients, choosing only from candidate foods found in the local dataset; an Editor confirms each suggestion. | S |
| FR-NUT-07 | Local mapping suggestions (ADR 0051, 0052): when the Python worker is available, the unmatched-ingredient report suggests a USDA food for each unmatched name, chosen by the bundled ingredient matcher and resolved against the local dataset only, with its confidence. An Editor confirms or dismisses each; confirming is the same as a manual mapping (FR-NUT-03). | S |

### 3.9 Home, navigation and preferences (HOME / UI)

| ID | Requirement | Pri |
| --- | --- | --- |
| FR-HOME-01 | Home page shows: search, recommended recipes, recently added, collections, and browse-by-tag. | M |
| FR-HOME-02 | Recommendations are rule-based: season tags matching the current month, highly rated not cooked in 60+ days, recently added, favorites. | S |
| FR-UI-01 | Light, dark and system themes; choice persists across sessions for anonymous visitors (cookie) and signed-in users (profile). | M |
| FR-UI-02 | Unit system and default scale preferences persist the same way. | S |

### 3.10 Accounts and administration (AUTH / ADM)

| ID | Requirement | Pri |
| --- | --- | --- |
| FR-AUTH-01 | Reading, searching, printing and exporting recipes require no sign-in. | M |
| FR-AUTH-02 | Creating, editing, deleting and importing recipes, and managing tags, collections and inventory, require sign-in with the Editor or Admin role. | M |
| FR-AUTH-03 | Settings, users, backups and restore require the Admin role. | M |
| FR-AUTH-04 | Optional TOTP two-factor authentication per account. | S |
| FR-ADM-01 | Audit log of every write: who, what, when, from which IP. | M |

### 3.11 Backup and restore (BKP)

| ID | Requirement | Pri |
| --- | --- | --- |
| FR-BKP-01 | On-demand backup of database + images + config into one archive with a manifest and checksum. | M |
| FR-BKP-02 | Scheduled backups (cron expression or simple daily/weekly picker); several schedules allowed, each writing to one allowed folder (e.g. daily to local disk, weekly to the NAS share). | M |
| FR-BKP-03 | Retention rules: keep last N, plus daily/weekly/monthly tiers (grandfather-father-son). | M |
| FR-BKP-04 | Restore from a listed backup or uploaded archive, after validation, with an automatic pre-restore backup. | M |
| FR-BKP-05 | Run now, and a run history (time, schedule, destination, result, file, size, error); status and failures shown on the admin dashboard; schedule changes audited. | S |
| FR-BKP-06 | Restore at initialization: a fresh install can start from a backup instead of empty, either with install.sh --restore \<archive> or from the first-run setup page ("Start new" or "Restore from backup"). Used to move to a new host with more resources. | M |
| FR-BKP-07 | Ad hoc restore at any time from the web UI (Admin) or from the server shell with recipewarden restore \<archive>, which works even when the web UI is down; the CLI stops the service, restores, migrates and restarts it. | M |
| FR-BKP-08 | Allowed backup folders (PennyWarden BKP-CFG-001 to 003): the config file lists folders the app may write backups to (Backup:AllowedFolders), empty by default except the built-in local backup folder. Each entry must be an absolute path without control characters, outside /home, /root and /run/user (rejected with the reason), and a folder if it exists; a missing folder is a warning, not an error. Duplicates and trailing slashes are normalized. Only the server owner edits the list. | M |
| FR-BKP-09 | sudo recipewarden apply-config (BKP-SVC-001): validates config without stopping anything; writes /etc/systemd/system/recipewarden.service.d/backup-folders.conf with one ReadWritePaths="-\<folder>" line per folder (removes it when the list is empty); never edits override.conf; daemon-reload, restart, wait for health, and restore the previous drop-in if health fails; prints what changed and each folder's mount source and type, with a warning for an added folder that is not mounted (#51); covers `Backup:LocalFolders` too; audits before/after folders and the OS user; supports --dry-run and --no-restart. The installer calls the same command. | M |
| FR-BKP-10 | Destination from config, never from the request (BKP-APP-001/002): the schedule screen offers only listed folders and saves the matching config entry; with no folders listed it explains how to add one and run apply-config. | M |
| FR-BKP-11 | Test button (BKP-APP-003): writes and deletes .recipewarden-write-test-\<random> in the chosen folder and reports success or the OS error with a hint ("Read-only file system" = run apply-config or restart; "Permission denied" = mount ownership). | M |
| FR-BKP-12 | Mount check (BKP-APP-009, #51, ADR 0064): before every run, Test and Health check, a folder other than the built-in one and `Backup:LocalFolders` must be on its own mount — not the filesystem holding `/` or the data directory, read from `/proc/self/mountinfo` after resolving symlinks; otherwise fail with "The backup folder is not mounted (it is on this server's own disk). Nothing was written." and write nothing. No marker file; old ones are ignored. `Backup:LocalFolders` lists folders deliberately on the server's disk: allowed like `Backup:AllowedFolders`, no mount check. | M |
| FR-BKP-13 | Atomic writes (BKP-APP-004): write .\<name>.partial in the destination, then rename; remove the partial file on failure. | M |
| FR-BKP-14 | Failure handling (BKP-APP-006): record the failed run, show Admins a banner, retry with backoff of 1, 2, 4 … hours (max 24); the next scheduled run still happens on time; a run missed while the app was stopped runs at the next start. | M |
| FR-BKP-15 | Encrypted backups (BKP-APP-008): archives are encrypted before leaving the server with a key pair created at setup. The app keeps only the public key; the private key is protected by a passphrase and given to the Admin once as a downloadable recovery kit. Restore (web, CLI or install --restore) asks for the kit and passphrase. | M |

### 3.12 Installation and operations (INST / OPS)

| ID | Requirement | Pri |
| --- | --- | --- |
| FR-INST-01 | A single install script installs missing dependencies, installs the app, creates a service user, configures and enables a systemd service that starts at boot. | M |
| FR-INST-02 | Install accepts the listening port and bind address (loopback, a specific host IP such as 192.168.1.15 for a tunnel on another container or VM, or all interfaces), both changeable later without reinstalling; it refuses a port already in use and suggests the next free one. | M |
| FR-INST-03 | The same script upgrades in place (with a pre-upgrade backup) and uninstalls (keeping data unless `--purge`). | M |
| FR-INST-04 | The installer creates the first admin account interactively, or from a one-time setup token shown in the console. | M |
| FR-OPS-01 | Health endpoint for monitoring; structured logs to journald and rolling files. | M |
| FR-OPS-02 | Admin health page: overall status; database size, WAL size, reclaimable free pages, last integrity check result and time, schema version, record counts; data volume total, used and free; space by category (database, images, import cache, backups, logs); backup volume free space and reachability, with its mount source and type, or "not mounted" (#51); last successful backup age; app version, uptime, memory. | M |
| FR-OPS-03 | Capacity tracking: a daily storage snapshot drives a 90-day growth chart and a "days until full" projection; configurable Warning and Critical thresholds raise a banner for Admins on every page and a clear recommendation (free space, add disk, or back up and restore to a larger host). | M |
| FR-OPS-04 | Maintenance actions on the health page: run integrity check, VACUUM (compact) the database, purge expired import files and trash, open the "move to a new host" guide. | S |
| FR-OPS-05 | Machine-readable status: /health/ready returns 503 when status is Critical (for Uptime Kuma or similar); optional outbound webhook (e.g. ntfy, Discord) on status change. | S |
| FR-OPS-06 | Python worker status (ADR 0051): the health page shows the worker's state (OK, unavailable, turned off) from a self-test at startup and the last call; an Admin can turn Python features off (`Python:Enabled`). When it is unavailable every feature falls back to the .NET behaviour (BR-119). `recipewarden python-selftest` checks it from the CLI. | M |

### 3.13 Non-functional

| ID | Requirement |
| --- | --- |
| NFR-01 Performance | Recipe and home pages render server-side in under 300 ms at p95 with 5,000 recipes on a 2-vCPU host; search returns in under 200 ms. |
| NFR-02 Footprint | Idle memory under 250 MB; runs on Debian 12/13 and Ubuntu 24.04/26.04 LTS x64 (arm64 a Should). Ubuntu 22.04 installs with a warning but is not tested (ADR 0054). |
| NFR-03 Accessibility | WCAG 2.2 AA: keyboard reachable, visible focus, 4.5:1 contrast in both themes, labelled forms, alt text on images. |
| NFR-04 Browsers | Current Safari (macOS/iOS), Chrome, Firefox, Edge; responsive from 360 px to desktop ultrawide (3440 px). |
| NFR-05 Security | Meets every rule in section 5; no high/critical vulnerable packages at release. |
| NFR-06 Quality | Every test passes on every build; line coverage at least 90% and branch coverage at least 85% in Core; 80% overall. |
| NFR-07 Reliability | SQLite in WAL mode; no data loss on service restart; backups verified by restore test in CI. |
| NFR-08 Maintainability | Warnings as errors, nullable enabled, analyzers on, central package management. |
| NFR-09 Privacy | No telemetry, no third-party scripts, fonts or CDNs; all assets served locally. |
| NFR-10 Python worker | On a 2-vCPU host: self-test under 3 s; `parse-ingredients` for 100 lines with FDC matching under 3 s p95; worker peak memory under 400 MB and none when idle (NFR-02's idle memory is unchanged); the Linux package grows by no more than 90 MB compressed (ADR 0051). |

## 4. Business rules

These rules are enforced in the domain layer (not only the UI) and each has unit tests.

### 4.1 Recipe data

| ID | Rule |
| --- | --- |
| BR-01 | A published recipe needs a title (1–200 chars), at least one ingredient and at least one step. Imports that miss these save as Draft. |
| BR-02 | Slugs are generated from the title and are unique. A published URL never stops working: when a published recipe's title changes, the slug follows it and every earlier published slug redirects (301) to the current one (ADR 0008). |
| BR-03 | Servings must be a positive number or a range of them ("6-8", ADR 0010; the high end above the low end); if unknown, the recipe defaults to 4 and is flagged "servings estimated". |
| BR-04 | The original ingredient text is always kept alongside parsed fields; a parse with confidence below 0.8 is flagged for review. |
| BR-05 | Deleting sends a recipe to trash; purge after 30 days is automatic; only Admin can purge immediately. |
| BR-06 | Concurrent edits are detected with a row version; the second save is rejected with a "changed by someone else" message and a diff. |

### 4.2 Attribution and imports

| ID | Rule |
| --- | --- |
| BR-10 | A recipe with source type Web must have a source URL and a display name; credit and link show on reading view, print and export, and cannot be hidden; the link opens in a new tab (#58). |
| BR-11 | Only an Admin can change a Web recipe's source type to another type, e.g. Personal when heavily adapted (any change away from Web, so the credit cannot be hidden by another route), and the change is audit-logged. |
| BR-12 | Copying a source image requires the user to tick the opt-in on that import; the image's original URL is stored with it. |
| BR-13 | Imported HTML is never stored or rendered as HTML: text is extracted and stored as plain text or restricted Markdown. |
| BR-117 | (M10, FR-IMP-12, ADR 0059) URL extraction order, for a fetched page or pasted HTML with a page address: JSON-LD → microdata; if that result is complete (title, ≥ 1 ingredient, ≥ 1 step) it wins; else, if site readers are on (setting `Import.SiteReaders`, Admin → Health, off by default), the host has a site scraper and the scraper's result is complete, it wins; else the .NET reading as before (incomplete structured data or the heading heuristic). The AI fallback (FR-IMP-09) follows unchanged. Turn it on once `import-compare` shows a gain (D6). |
| BR-118 | (FR-IMP-11) Second-opinion comparison: quantities equal within 0.001 (ranges compare both ends), units equal after the unit alias table, food names equal after removing the FoodMatcher modifier words and plurals, with "or" read as "and" (alternatives). A count word the .NET parser keeps in the name ("6 garlic cloves") that the NLP parser reads as the unit ("6 cloves garlic") is the same reading. Only quantity, unit or food differences are flagged; preparation and notes are not. |
| BR-119 | Python results are advisory: a failure, timeout or invalid response never blocks an import, a save or a page; the .NET result is used and the event is logged once per request (ADR 0051). |
| BR-124 | (FR-IMP-04, ADR 0056) Two recipes in one file are batch sizes of one recipe when their titles match once a batch word is removed ("(Single Batch)", "Double", "x2", "for 12") and their ingredients overlap by more than 80% with one consistent ratio (at least 70% of matched amounts within ±15%). |
| BR-125 | Only the base batch ("single", else the one without a batch word) is imported. The other's differences from the base scaled by the ratio (ingredient lines off the ratio or in only one, servings, pan, times, steps, notes) go into the base's notes, and the review offers "Import it as its own recipe". |
| BR-126 | Recipes whose titles still differ without a batch word are variations: always separate drafts. Two versions of one ingredient group ("Sauce (Side Dish)", "Sauce (Taco Topping)") get a review warning, not a change. |
| BR-127 | Loose Markdown: dividers and in-file links are dropped; servings and times are read from bullets ("- **Prep:** 10 minutes", "Bake:"); a pan under Yield prefills the pan; a bold line with a colon before a numbered item (`**Char corn:**`, BR-138), or a `###` heading holding one step, is that step's heading; indented bullets stay in their step; italics are removed; a Nutrition section becomes the imported panel. |
| BR-128 | (FR-IMP-13) A photo import's credit is Personal with the optional source name typed on the import form (e.g. "Grandma Ruth's card") and no URL. |
| BR-129 | (FR-IMP-13) The model writes `[unclear]` for what it cannot read; those lines are warnings on the review page. A recipe from a photo cannot be saved while an ingredient amount (the part before the unit or name) still holds `[unclear]`; elsewhere a leftover marker only warns. |
| BR-130 | (FR-IMP-13) Photo import is unavailable, with a message saying why, when the AI parser is off, the model is not marked image-capable, or the monthly cap is reached; nothing is sent in any of these cases. |
| BR-131 | (FR-IMP-13) The photos are sent in the order chosen, in one call; the import keeps the re-encoded photos for 30 days (FR-IMP-08) for "Re-parse with AI", and "Save the card photo with the recipe" (ticked by default) keeps them as the recipe's card images in that order. |
| BR-132 | (ADR 0056 amendment 1) When an import lists two or more versions of one ingredient group ("Sauce (Side Dish)", "Sauce (Taco Topping)"), the review warns and offers: keep one version and drop the others; keep one and move the others to the notes as a list; or split into one draft per version, titled "Title (Version)", each with the shared groups. The warning goes when it is resolved. |
| BR-133 | (FR-IMP-04, ADR 0062) Inside one `# ` recipe, `## ` headings that each hold their own Ingredients and Steps sections and either their own facts (yield, servings, times) or a version word ("based", "style", "version", "classic" …) are versions: one draft each, titled "Title (Version)" (merged into the title's own bracket when it has one). Lines before the first `## ` heading are every version's description; shared sections before the first version go into every version's notes. A second Ingredients section whose heading names a batch, with its Steps, is folded by BR-124/BR-125. |
| BR-134 | (ADR 0062) Under a Yield, Makes or Servings heading a line is that fact without a keyword; other lines there go to the notes. In a yield, "approximately", "approx.", "roughly", "around", "about" and "~" read as "about", and words after "of" following the unit are dropped ("Approximately 1 1/2 cups of sauce" → "about 1 1/2 cups"). Time headings accept a bare "10 minutes" and "~10 minutes". |
| BR-135 | (FR-SCL-06, ADR 0062) When an import states no yield, the review prefills Makes with the BR-111 estimate in US cups (Tbsp under ¼ cup, quarts from 8 cups, to ½, ⅓ or ¼) and warns, naming what was not counted; no estimate when nothing counts or more than half the lines with an amount do not. Saved unchanged it is an Estimated yield; changed, it is Entered. |
| BR-136 | (FR-IMP-09, ADR 0062) The AI parser is asked for `yield:` only when the text states it, and for one recipe-md document per recipe or version (a batch size goes in the notes); every valid document becomes a draft. "Re-parse with AI" on one draft keeps the document whose title matches it (same title, else most title words in common, else the first). An AI yield that is not an amount becomes a remark. |
| BR-137 | (FR-IMP-14, ADR 0063) recipe-md image references (`image:` and the first `![…](path)` under a step) are resolved only inside the zip, relative to the recipe file's folder; web addresses, absolute paths and paths above the zip's root are never opened. A missing or refused image is a review warning naming the path, never a failed import; a plain .md that names images is told to import the .zip. On save, a step image goes to the step with the same text, else the same position when the step count is unchanged, else it is left out with a notice. |
| BR-138 | (FR-REC-02, ADR 0065, #72) Steps box, editor and every import: a line `## Name` (also `##Name`, `### Name`) or a short line ending in ":" starts a section; each section is numbered from 1. `**Heading:**` (colon inside or right after the bold) at the start of a step, or on its own line just before it, is the step's heading. Bold without the colon is bold text. The box writes sections as `## Name` and headings as `1. **Heading:**` with the text indented below. A plain line with no marker is a step. |
| BR-139 | (FR-REC-01, FR-VIEW-01/02, ADR 0065, #72) Step text keeps `**bold**` (`__bold__` is stored as `**`), `*italic*` and `++underline++`. A marker counts only with a partner and with no space just inside it. Pages show them as strong, em and u around encoded text (SEC-22); headings and section names are plain; search, JSON-LD, timers and the pan reader use the text without markers. |
| BR-140 | (FR-REC-01, FR-REC-03, ADR 0065, #72) Ingredients: a line `## Name` (also `##Name`, `### Name`) is a group heading, as are "Name:" and "For the …" lines (unchanged). The box writes groups as `## Name`. |
| BR-141 | (FR-REC-02, ADR 0066, #73) Once, on the first start after the upgrade to 1.1.1, recipes (trash included) with a step that looks like a section name are listed for Admins: no heading or photo, one to four Title Case words, no digits, brackets or ending punctuation, and another step after it in the same section. Nothing is changed; Done, saving the recipe or Clear all takes recipes off the list, and the review does not run again. |
| BR-142 | (FR-IMP-13, ADR 0067, #78) The photo form has one slot per photo, "Photo 1 (front)", "Photo 2 (back)", then "Photo 3" and "Photo 4" ("Add another photo"); each slot shows a thumbnail with Move up and Clear. Photos are sent in slot order, empty slots skipped, and with two or more each image follows a "Photo N of M" label. |
| BR-143 | (FR-IMP-13, ADR 0067, #78) The model writes only the one recipe that carries across the photos, or the one with the recipe title the Editor typed, ignoring other recipes' text in the frame, their yields included. The optional title is one line of at most 200 characters, refused otherwise before anything is sent, and kept with the photos for "Re-parse with AI". |
| BR-144 | (FR-IMP-13, ADR 0067, #78) Printed amounts and wording are the recipe; handwritten amounts or changes go into Notes, each as its own line starting "Handwritten:", and review lists each such line with the warning "Handwritten notes were found. Check the amounts against the photo". It only warns. |
| BR-145 | (FR-IMP-13, FR-REC-02, #79) The recipe editor's photo panel lists the recipe-card photos in order with Move up, Move down and Remove, and "Add a card photo" (UploadValidator and SEC-52, like other photos) on any recipe, up to 4; a fifth is refused with a message before anything is stored. Like the other photos these leave the form's version alone (BR-06). A removed photo goes with the unreferenced-image cleanup. The recipe page and the Markdown zip export follow the order. |

### 4.3 Scaling and conversion

| ID | Rule |
| --- | --- |
| BR-20 | Scaling multiplies quantity (and range max) by the factor, then the display planner picks a unit and tool combination. |
| BR-21 | Rounding tolerance: ±2% for baking/precision recipes, ±8% otherwise. The planner never exceeds 3 tool fills per ingredient ("1 cup + 2 Tbsp + 1 tsp"). |
| BR-22 | Weight is preferred over volume when (a) an active scale exists, (b) a density is known, and (c) the recipe is baking or the ingredient is a dry solid; the original volume shows as a secondary line. |
| BR-23 | Volume↔weight conversion is only offered when a density exists for that ingredient; otherwise the original unit is kept and no guess is made. |
| BR-24 | Unit escalation: amounts move to the next larger unit when they would need more than the tool cap (e.g. 16 Tbsp → 1 cup; 48 tsp → 1 cup). |
| BR-25 | Vague quantities keep their word in the text ("pinch salt") and show the approximate amount as a hint; scaled vague amounts above 4 pinches convert to the nearest tool. "To taste" never scales. |
| BR-26 | Yield conversions are shown as an "about" range with the basis ("boneless breast, \~25% cooking loss"), never as an exact amount. |
| BR-27 | Count items: round to the nearest whole; eggs round to the nearest half and express halves as "+ 1 yolk" in ordinary recipes, or "4½ eggs (4 eggs + 2 Tbsp beaten egg)" in baking/precision recipes (ADR 0012). |
| BR-28 | Fractions display with denominators 2, 3, 4, 8 only (and 16 for tsp); decimals for metric (1 decimal for g under 10 g, whole g otherwise; ml whole). |
| BR-29 | Times are not scaled automatically; a note warns that cook times may change for scaled recipes above 2x or pan changes. |
| BR-110 | Container factor = (container capacity × fill % × container count) ÷ finished yield, both in ml. Default fill %: 90% for bottles and jars, 85% for freezer containers (expansion), 100% for serving dishes; editable per container and per use. |
| BR-111 | Container scaling needs a finished yield. If none is stored, the user can enter one, or the app estimates it from the sum of ingredient volumes it can convert, listing the ingredients it could not include and labelling the result "estimate". Precedence: measured > entered > estimated. |
| BR-112 | A weight-based yield can fill a volume container only if a finished-product density is entered; otherwise the option explains what is missing instead of guessing. |
| BR-113 | After the display planner rounds amounts (BR-21, BR-27), expected fill is recalculated; if rounding moves the yield more than 5% from the target, the result warns ("rounding eggs puts you about 7% over: may overflow"). |
| BR-114 | Requesting more containers than are owned is allowed but noted ("you have 2; this needs 3"). Container scaling is a view like any scale (BR-20, FR-SCL-03) and can be printed, exported or added to a shopping list. |
| BR-115 | A bare "oz" on a water-like liquid (Form = Liquid, density 0.85 to 1.15 g/ml: broth, milk, cream, wine, juice) counts as fluid ounces whenever the amount is converted, scaled or summed (BR-20, BR-22, BR-111). Thick liquids (honey, syrups), other forms, foods without a density and unmatched lines keep weight. At 1x as written the line is shown as typed, and BR-22's automatic weight is decided on the written unit (ADR 0049). |

### 4.4 Kitchen inventory and suggestions

| ID | Rule |
| --- | --- |
| BR-30 | Any add, retire or edit of a tool increments the inventory version. |
| BR-31 | Each recipe stores the inventory version at which suggestions were last accepted (`InventoryVersionSeen`). On view, suggestions are re-evaluated in memory against the snapshot at that version; viewing never writes (SEC-31, ADR 0017). Measures (spoons, cups) apply at once; a new scale is offered as weights. Dismissing or applying needs Editor and moves the stored version. |
| BR-32 | A suggestion is shown only if it changes at least one displayed amount, tool or method, and it is keyed (e.g. `scale:flour`) so a dismissal is remembered per recipe. |
| BR-33 | If no measuring tools are in the inventory, the planner assumes a standard US set (1/4, 1/2 and 1 tsp; 1 Tbsp; 1/4, 1/3, 1/2 and 1 cup) and says so. |
| BR-120 | (ADR 0055) A kitchen tool keeps only its type's fields: size (spoons, cups, jugs, containers, scales, pans), scale units (scales), fill % (containers). The form shows only those; anything else posted is cleared on save. |
| BR-121 | A scale's resolution is its smallest step, from the "Max … x [step]" label; a bare number is grams; at most 50 g. Units are g and oz (ml and fl oz modes assume water; lb is shown from oz). |
| BR-122 | Each ingredient line has a measure: Auto (BR-22), Weight or As written. Applying a scale suggestion weighs the ticked lines and stores As written on the unticked ones; Show me weighs ticked lines for that view only. A choice follows its line while the line's text is unchanged. |
| BR-123 | A weight under five steps of the scale shows "Small amount for this scale: weigh onto a zeroed plate, or use …" with the spoon amount; it never blocks the choice. |
| BR-56 | (ADR 0018 amendment 1) A measuring cup, spoon or jug can list its markings, one set per line ("4 cups by 1/2", "1 quart by 1/3", "1000 ml by 100", "1/8 to 1 cup by 1/8" for an adjustable cup); at most 4 sets of 48 marks. The planner treats each mark as one fill and uses at most one mark per amount, with fixed measures for the rest; with the same number of fills, fixed measures win. Marks a fixed measure already gives add nothing. |
| BR-57 | (ADR 0018 amendment 1) One measure of each size is enough; My Kitchen says so. Retiring a measure that is the only active one giving a size asks first, listing the sizes lost; sizes another tool still gives are named with that tool after the retire. |

### 4.5 Shopping lists

| ID | Rule |
| --- | --- |
| BR-40 | Items merge only when the ingredient matches and units are convertible; otherwise they list as separate lines under the same ingredient. |
| BR-41 | Merged quantities round up to purchasable amounts where a package size is known (e.g. butter in 1/2 cup sticks). |
| BR-42 | Each item keeps links to the recipes it came from. |
| BR-43 | (ADR 0057) A staple needed by a recipe on the list starts as *to check*, with the merged amount and its recipes. It is never added to or dropped from the main list without someone choosing. |
| BR-44 | *Have it* marks it checked off for this list only; *Need it* moves it to the main list in its store section, merged by BR-40/41. Either can be undone. Answering is anonymous like a tick (ADR 0028). |
| BR-45 | A restock item uses the staple's usual amount ("1 dozen" = 12), else no amount. If a recipe on the list needs the same food the two merge into one item showing both sources ("Restock"). A staple is restocked once per list. |
| BR-46 | Unanswered staples do not stop a list from finishing; the heading shows "N staples to check" while any are unanswered. |
| BR-47 | Ticking a restock item records when its staple was last bought; the walk-through shows "last bought 3 weeks ago". |
| BR-48 | A shopping line records whether its food was a staple when it was added, so changing the staples list never moves items on open lists. |
| BR-49 | (ADR 0057 amendment 1) Editors can add, rename, reorder and remove the staples' kitchen locations (at most 20, names up to 24 characters, each once). A renamed location keeps its staples; a removed one's staples move to "Other", which is always last and cannot be renamed or removed. |

### 4.6 Nutrition and allergens

| ID | Rule |
| --- | --- |
| BR-50 | Nutrition precedence: manual > imported > calculated. Calculated nutrition with completeness below 70% displays as "partial". |
| BR-51 | Nutrition is per serving and unchanged by scaling (servings scale with it). |
| BR-52 | Allergen detection uses the ingredient catalogue mapping plus keyword rules; manual overrides win and survive re-detection. |
| BR-53 | (M6, ADR 0009) A "free of" filter excludes any recipe with that allergen detected or manually set, and also recipes with unmatched ingredients unless the user chooses "include unverified". |
| BR-54 | Nutrition data is local only: the app never calls a nutrition service. Mapping precedence for an ingredient: Editor mapping > custom food > automatic name/alias match. Unmapped ingredients lower completeness (BR-50) and appear in the unmatched report. |
| BR-55 | (ADR 0036 amendment 1) An ingredient line the allergen check cannot finish is never reported as free of allergens: it may contain every allergen until the recipe is checked again. The check's time limit is 2 s (the word lists match in time linear in the line's length). |
| BR-116 | (FR-NUT-07) A food suggestion is shown only if its FDC id matches a local, non-removed `NutrientRef`, with confidence ≥ 0.75; it is never applied without an Editor; precedence stays Editor mapping > custom food > automatic exact match (BR-54). Dismissed suggestions are not shown again for that name and engine version. |

### 4.7 Backups

| ID | Rule |
| --- | --- |
| BR-60 | A backup is a consistent snapshot: SQLite online backup (not a file copy) plus images, config and a manifest with app version, schema version and SHA-256 of each part. |
| BR-61 | Retention deletes only files that its own successful runs recorded in that folder (never by name pattern, never other files on the share), and never deletes the most recent successful backup or any pre-restore/pre-upgrade backup younger than 30 days. |
| BR-62 | Restore only accepts archives whose manifest validates, whose checksums match, which decrypt with the supplied recovery kit and passphrase, whose schema version is equal or older (then migrated), and whose database passes `PRAGMA integrity_check`. |
| BR-63 | During restore the site shows a maintenance page; writes are blocked. |

Additional restore rules:

| ID | Rule |
| --- | --- |
| BR-64 | Restore at initialization applies the same validation as BR-62. Recipes, images, users, tool inventory and app settings come from the archive; network settings (bind IP, port, trusted proxy, allowed IPs) always come from the new install, so a host move with a new IP works without editing config. |
| BR-65 | Archives from a newer app version are refused with the message "Install version X or later, then restore". Older archives are migrated forward after restore. |
| BR-66 | After a restore at initialization, the setup page is disabled and sign-in uses the accounts from the backup. |

### 4.8 Health and capacity

| ID | Rule |
| --- | --- |
| BR-80 | Status is the worst of all checks: OK, Warning or Critical. |
| BR-81 | Disk thresholds apply to each volume holding data or backups. Defaults: Warning below 20% or 2 GB free; Critical below 10% or 500 MB free; both configurable. |
| BR-82 | Projection: linear trend of used bytes over the last 30 daily snapshots; "days until full" shows only when at least 7 snapshots exist and growth is positive; Warning when under 60 days, Critical when under 14. |
| BR-83 | Database: Critical if the last integrity check failed; Warning if reclaimable free pages exceed 25% of the file (suggest VACUUM) or the WAL file exceeds 64 MB. Quick check runs daily, full integrity check weekly. |
| BR-84 | Backups: Warning when the last successful backup is older than 2x its schedule interval (or 48 h if none is scheduled); Critical after 7 days or when the backup destination is unreachable. With no backup yet, the age counts from when health tracking began (ADR 0037). |
| BR-85 | Recommendations are explicit: below threshold with mostly backups → tighten retention or move backups off-volume; database or images dominant → add disk or migrate to a larger host (link to guide). |

### 4.9 Export for AI

| ID | Rule |
| --- | --- |
| BR-90 | Export for AI never calls an AI service; it only prepares exports and accepts replies. The only outbound AI traffic is the optional AI parser (FR-IMP-09, FR-NUT-06), which stays off until an Admin enables it. |
| BR-91 | AI exports contain recipes, optional kitchen inventory and unit preferences only; never user accounts, audit data, settings, IPs or backup data. |
| BR-92 | Source attribution is always included in the export and preserved on re-import; AI-adapted recipes gain the note "Adapted with AI assistance on \<date>" and link to their parent. |
| BR-93 | AI replies are imported through the normal import pipeline (sanitizing, validation, review); nothing is saved without the review step, and the default is a new variant, never an overwrite. |
| BR-94 | Goals are optional; with none selected the export uses a general "review and suggest improvements" prompt. Each selected goal adds one instruction built from its template, using the recipe's own ingredient names where the goal refers to an ingredient. |
| BR-95 | Every generated prompt ends with the same reply contract: return the full revised recipe in recipe-md v1, keep the source block unchanged, and add a "## Changes" section listing each change and why. The import (FR-EXP-05) shows that section in the review and stores it in the variant's notes. |
| BR-96 | Conflicting goals are flagged before generation (e.g. "reduce garlic" and "increase garlic"); the user picks one or confirms both with a note. |
| BR-97 | The preview is always editable and what the user copies is exactly what they see. Free text typed into goal details is inserted as quoted text, never as template instructions. |

**Goal catalogue (built-in templates, editable per FR-EXP-08)**

| Goal | Details asked | Instruction added to the prompt |
| --- | --- | --- |
| Improve flavour | Overall or a specific aspect (depth, brightness, heat, savoury) | Suggest changes to improve \<aspect> without changing the dish's character. |
| Reduce a flavour or ingredient | Ingredient or flavour (picked from the recipe or typed), how much: a little / noticeably / a lot | \<Ingredient/flavour> is too strong; reduce it \<amount> and rebalance anything that depended on it. |
| Increase a component | Component (filling, sauce, topping, crust, protein, veg) and target (e.g. +50%, "double") | The \<component> needs to be \<target>; scale that part and adjust anything it affects (seasoning, binding, bake time, pan size). |
| Fix a texture problem | Too dry / wet / dense / runny / tough / soggy | Last time it came out \<problem>; diagnose likely causes and fix them. |
| Healthier | Lower sodium / sugar / fat / calories; more protein / fibre | Make it \<target> while keeping it satisfying; show nutrition-relevant swaps. |
| Avoid an allergen or ingredient | From the allergen list or typed | Make it free of \<item> with tested substitutions. |
| Cheaper or pantry-friendly | Budget note, ingredients to use up | Reduce cost / use \<ingredients on hand>. |
| Adapt to my tools | Uses My Kitchen (inventory included automatically) | Adapt the method to the equipment listed. |
| Make-ahead or freezer | Freeze, refrigerate, batch | Restructure for make-ahead, with storage and reheating steps. |
| Clarify the steps | — | Rewrite unclear steps, add doneness cues, keep amounts. |
| Custom | Free text | \<text> |

Common details for every prompt: "What happened last time" (free text), keep servings (yes/no), max total time, must-keep ingredients, and "ask me clarifying questions before rewriting" (on/off).

**Example generated prompt** (goals: reduce garlic a little; increase filling to double; ask questions first):

```text
I'm working on my recipe "Spinach & Ricotta Stuffed Shells" (attached below in recipe-md v1 format).

What I want to change:
1. The garlic is too strong. Reduce it a little and rebalance anything that depended on it.
2. The filling needs to be doubled. Scale that part and adjust anything it affects
   (seasoning, binding, number of shells, pan size, bake time).

Last time: "filling ran out after about 15 shells".
Constraints: keep it to 6 servings; must keep ricotta and spinach.

Before rewriting, ask me any clarifying questions you need.

When we're done, reply with the complete revised recipe in recipe-md v1 (same front matter fields,
source block unchanged) followed by a "## Changes" section listing each change and why.
```

## 5. Security rules

The app is internet-reachable through the tunnel, so it is built as a public web app: deny by default, validate everything, trust nothing from the network. Rules are grouped by threat; each maps to OWASP Top 10 categories and has automated tests.

### 5.1 Authentication and sessions

| ID | Rule |
| --- | --- |
| SEC-01 | ASP.NET Core Identity with its default PBKDF2 password hashing; minimum 12-character passwords checked against a bundled common-password list. |
| SEC-02 | Lockout after 5 failed sign-ins for 15 minutes; generic "invalid sign-in" message (no user enumeration). |
| SEC-03 | Auth cookie: `Secure`, `HttpOnly`, `SameSite=Lax`, `__Host-` prefix, 8-hour sliding expiry, 30-day max with "remember me". Security stamp validated every 5 minutes so password/role changes end other sessions. |
| SEC-04 | Optional TOTP 2FA with recovery codes; Admin accounts are prompted to enable it. |
| SEC-05 | No self-registration endpoint exists. First admin comes from the installer; later accounts from Admin only. |

### 5.2 Authorization and privilege escalation

| ID | Rule |
| --- | --- |
| SEC-10 | Fallback authorization policy requires an authenticated user; anonymous access is granted explicitly, per page, only to read-only pages listed in section 7. A test enumerates every endpoint and asserts its policy. |
| SEC-11 | Roles: Admin, Editor. Policies, not role strings, are checked in code (`CanEditRecipes`, `CanAdminister`). |
| SEC-12 | Only Admin can create users or change roles; the last Admin cannot be demoted, locked or deleted; a user cannot change their own role. |
| SEC-13 | Request models are dedicated input DTOs with only the editable fields (no binding to entities), preventing overposting of IDs, roles, owner or audit fields. |
| SEC-14 | Every write re-checks authorization server-side, including htmx partial endpoints and file endpoints. |
| SEC-15 | The first-run /setup page exists only while no Admin account exists and requires the one-time setup token printed by the installer; it is permanently disabled once setup or a restore completes. Restore uploads there follow SEC-54. |

### 5.3 Injection and output encoding

| ID | Rule |
| --- | --- |
| SEC-20 | All database access via EF Core LINQ or parameterized SQL. `FromSqlRaw`/`ExecuteSqlRaw` with string interpolation is banned (analyzer + test). |
| SEC-21 | FTS5 search input is tokenized and quoted by the app; raw user input is never passed as an FTS query expression. |
| SEC-22 | All output is Razor-encoded. User Markdown (notes, descriptions) renders with Markdig with raw HTML disabled, then passes through an HTML sanitizer allow-list. Step emphasis (BR-139) is built as strong, em and u tags around encoded text; no HTML is parsed from step text. |
| SEC-23 | Content-Security-Policy: `default-src 'self'; script-src 'self' 'nonce-…'; style-src 'self'; img-src 'self' data:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'`. No inline event handlers. No inline script except the recipe page's JSON-LD data block (`application/ld+json`, never run, encoded so it holds no `< > &`; ADR 0050). |
| SEC-24 | Shell commands (installer, backup) never interpolate user input; the app never invokes a shell. |

### 5.4 Cross-site request forgery

| ID | Rule |
| --- | --- |
| SEC-30 | Antiforgery tokens on every unsafe method (POST/PUT/PATCH/DELETE), including htmx requests via a header. |
| SEC-31 | GET and HEAD never change state (theme toggle for anonymous users is a cookie set client-side). |

### 5.5 Server-side request forgery (URL import)

| ID | Rule |
| --- | --- |
| SEC-40 | Only `http`/`https` URLs on ports 80/443. |
| SEC-41 | Resolve DNS first and refuse loopback, private (RFC 1918), link-local, CGNAT, multicast, IPv6 ULA and cloud-metadata addresses; connect to the vetted IP. Re-check on every redirect (max 3). This protects the rest of the home network. |
| SEC-42 | 10 s timeout, 5 MB response cap, `text/html` (or `application/xhtml+xml`) or `application/ld+json` only; images 10 MB and JPEG, PNG or WebP only. The cap applies after decompression. |
| SEC-43 | URL import is Editor-only and rate-limited to 20 per hour per user. |
| SEC-44 | AI endpoints are set only by an Admin. The Claude API host is allow-listed by name; an OpenAI-compatible endpoint on the LAN is the single permitted exception to SEC-41, for that exact host and port only. All AI calls go through SafeFetcher with a 60 s timeout and response size cap. |
| SEC-45 | API keys are encrypted at rest with ASP.NET Core Data Protection, write-only in the UI (shown as "set"), and never written to logs, audit details, AI exports or error pages. |
| SEC-46 | Only recipe content is sent (the extracted import text, photos re-encoded under SEC-48 with the recipe title the Editor typed for them (BR-143), or ingredient names for mapping suggestions); never user, account, inventory, audit or settings data, file names or the source name typed for a photo import. |
| SEC-47 | Model output is untrusted data: size-capped, parsed against the recipe-md schema, sanitized like any import (BR-13, SEC-22), and saved only after human review. The parser has no tools or actions, so instructions hidden in a source page cannot make it do anything but return text. |
| SEC-48 | Photos sent to an AI provider are only re-encoded copies (orientation applied, no EXIF, GPS or other metadata, long edge at most 1568 px, JPEG); the original upload is never sent or stored. An AI request body is capped at 4 MB and checked before connecting. |

### 5.6 File uploads

| ID | Rule |
| --- | --- |
| SEC-50 | Allow-list by extension and magic bytes: .md/.txt, .docx, .pdf, .zip (recipe export, FR-IMP-14), .jpg/.png/.webp. Macro formats (.docm) and legacy .doc are refused. Photo import (FR-IMP-13) uses the image allow-list; HEIC is refused with a message asking for JPEG. |
| SEC-51 | Size caps: documents 20 MB, images 10 MB; .docx decompressed size capped at 50 MB and 2,000 entries (zip-bomb guard). A recipe .zip (FR-IMP-14): 50 MB, at most 2,000 entries and 200 MB unpacked (declared and counted while reading), no encrypted entries, entry names checked as SEC-54, each recipe file 20 MB and image 10 MB; nothing is extracted except re-encoded images (SEC-52). |
| SEC-52 | Images are decoded and re-encoded (strips EXIF/GPS and any payload), resized to max 2400 px, stored under random names outside the web root, served through a controller with `X-Content-Type-Options: nosniff`. The same re-encoding applies to photos kept from a photo import (SEC-48). |
| SEC-53 | PDFs are parsed for text only; embedded JavaScript, forms and attachments are ignored. |
| SEC-54 | Restore archives are validated before extraction: no absolute paths or `..` entries (zip-slip), size caps, manifest checksums. |

### 5.7 Transport, headers and network

| ID | Rule |
| --- | --- |
| SEC-60 | Kestrel binds to the IP and port chosen at install (`--bind`, `--port`), changeable later with `install.sh --reconfigure`. Supported: `127.0.0.1` when cloudflared runs on the same host; a specific host IP (e.g. `192.168.1.15`) when cloudflared runs in its own container or VM; `0.0.0.0` only with a warning. For any non-loopback bind, the installer restricts the port to the tunnel host IP(s) in the host firewall (nftables/ufw if present), and the app refuses connections whose remote IP is not in `Network:AllowedSourceIps` (tunnel host by default, plus any LAN addresses you add). |
| SEC-61 | Forwarded headers are accepted only from configured proxy IPs (the cloudflared host, set by `--trusted-proxy`, e.g. the tunnel container's IP); the client IP comes from `CF-Connecting-IP` only when the request came through a trusted proxy. |
| SEC-62 | Headers: HSTS (1 year), `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin`, `Permissions-Policy` (camera, mic, geolocation off), `Cross-Origin-Opener-Policy: same-origin`. |
| SEC-63 | Rate limits: sign-in 10/min per IP, writes 120/min per user, search 60/min per IP. |
| SEC-64 | Cloudflare Access protects the whole site and allows only household emails (D-02); the app still enforces its own sign-in for writes. /health and /health/ready get a bypass policy limited to the monitoring host. If Access is ever loosened, keep at least an Access policy on `/manage/*`, `/admin/*` and `/account/*`. |

### 5.8 Host, secrets and data

| ID | Rule |
| --- | --- |
| SEC-70 | Service runs as a dedicated non-login user with systemd hardening: `NoNewPrivileges`, `ProtectSystem=strict`, `ProtectHome`, `PrivateTmp`, `ReadWritePaths` limited to the data and log directories plus the allowed backup folders (apply-config drop-in), UMask=0077, PrivateDevices=true, `CapabilityBoundingSet=` empty. |
| SEC-71 | Config in `/etc/<app>/` (0640, root:app). Data in `/var/lib/<app>/` (0750). Backups 0600. No secrets in the repo; Data Protection keys persisted to the data directory. |
| SEC-72 | Logs never contain passwords, cookies, tokens, or full request bodies. |
| SEC-73 | Errors show a generic page with a correlation ID; stack traces only in Development. |
| SEC-74 | Backup destinations are never taken from request text: the saved value is the normalized matching entry from Backup:AllowedFolders (path-injection protection, BKP-APP-001). The app never mounts or authenticates to remote storage. |
| SEC-75 | The backup private key is never stored on the server; the passphrase is never logged or persisted; a restore with a wrong kit or passphrase fails before any change. |

### 5.9 Supply chain

The repository is public (ADR 0005). The pipeline uses these gates; GitHub code scanning (CodeQL), free for public repositories, is a candidate addition decided separately:

| ID | Rule |
| --- | --- |
| SEC-80 | Dependabot alerts and version updates for NuGet, npm (if any) and GitHub Actions. |
| SEC-81 | CI fails on `dotnet list package --vulnerable --include-transitive` with high or critical findings. |
| SEC-82 | .NET analyzers (`AnalysisMode=Recommended`) with the security rules (CA2xxx, CA3xxx, CA5xxx) raised to errors; warnings as errors. |
| SEC-83 | gitleaks secret scan on every push and as a local pre-commit hook. |
| SEC-84 | Actions pinned to commit SHAs; workflow `permissions: contents: read` by default. |

### 5.10 Python worker

ADR 0051. The worker is an adapter for parsing and matching; these rules apply to every Python feature.

| ID | Rule |
| --- | --- |
| SEC-90 | The worker makes no network connections: a guard installed before any third-party import makes `connect`, `create_connection` and `getaddrinfo` fail; all models and data are bundled in the package. |
| SEC-91 | The worker is started only by the app, without a shell, with a fixed argument list, `-I -B` and an allow-listed environment. Its input is JSON on stdin; it never receives file paths, commands or URLs to fetch. |
| SEC-92 | Limits: request 6 MiB, response 2 MiB, 20 s (selftest 30 s), at most two worker processes at a time; on breach the process tree is killed and BR-119 applies. |
| SEC-93 | Worker output is untrusted: strict JSON contract (unknown members rejected), lengths capped, text sanitized like any import (BR-13, SEC-22), never rendered as HTML; FDC ids are resolved locally only. |
| SEC-94 | Python files are installed root-owned and read-only inside the release directory; the worker runs as the service user inside the existing sandbox (SEC-70) with no extra writable paths, and loads no models or pickles from outside the package. |
| SEC-95 | Python dependencies are pinned with hashes, installed from wheels only (`--only-binary :all:`); CI fails on a known-vulnerable package (pip-audit) or on a licence outside `python/licences-allowed.txt` (ADR 0053); Dependabot watches the lock file. |

## 6. UX standards and workflows

The site should feel like a well-designed cookbook: calm, readable, fast, and usable with flour on your hands.

### 6.1 Standards

| ID | Standard |
| --- | --- |
| UX-01 | Mobile-first responsive layout; single column under 768 px; recipe page uses two columns (ingredients / steps) at 1024 px and up. |
| UX-02 | Touch targets at least 44 x 44 px on touch screens (`pointer: coarse`); 36 px controls with a mouse or trackpad (ADR 0047). Primary actions reachable with one thumb on phones (bottom tab bar). Cook mode and shopping check-off stay large on every device. |
| UX-03 | Theme: light, dark, system. Applied before first paint (inline-free: a tiny external script reads the cookie) so there is no flash. Toggle in the header on every page. |
| UX-04 | Type: system font stack, 18 px base body on recipe pages and cook mode, 1.6 line height, max 70 characters per line for steps; other pages 15 px (ADR 0047). |
| UX-05 | Fractions render as proper glyphs or super/sub fractions (½, 1¼); units abbreviated consistently (tsp, Tbsp, cup, oz, lb, g, ml). |
| UX-06 | Scaled or converted amounts are visibly marked (an accent edge on the line) and say what was written underneath ("Written: 24 oz. chicken broth"), readable on a phone. |
| UX-07 | Every destructive action has a confirm step or an undo toast; deletions go to trash. |
| UX-08 | Forms validate inline and on the server with the same messages; errors summarize at the top and link to fields. |
| UX-09 | Empty states explain the next action ("No recipes yet — Add or Import one"). |
| UX-10 | Loading over 300 ms shows a skeleton or spinner; imports show step progress (fetching, parsing, review). |
| UX-11 | Readers never see edit controls; signed-in editors see an "Edit" button on the recipe and a "Manage" menu. |
| UX-12 | Print uses a dedicated stylesheet: black on white, no images except optional finish image thumbnail, ingredient checkboxes, page-break avoidance inside steps. |
| UX-14 | The recipe page works with the browser's reader mode (Safari Reader, Chrome Reading mode, Firefox Reader View): one article marked as a schema.org Recipe, each ingredient line and step a paragraph, `og:type=article` with a description in the head, schema.org Recipe JSON-LD for Safari HomeView and search engines (ADR 0050 and amendment 1: yield in servings, whole description, absolute image addresses, `HowToSection` for named step sections, category and cuisine from typed tags, total time from prep + cook when not given, calories only from a complete estimate, no rating), tools in asides, and the reader shows the description, ingredients (with groups), steps and notes without the page's controls (ADR 0048). |
| UX-13 | One design system (ADR 0047, docs/ui-standards.md): shared colour tokens in both themes, one control height, labelled fields that line up, cards, pills, original line icons. A rule changes in the standards and the shared CSS, never on one page. Every main screen fits its window on a phone and a desktop in both themes. |
| UX-15 | (ADR 0060) Every page links the tab icon (favicon.ico and an SVG), an Apple touch icon and a web app manifest named from the site name, with 192 and 512 px icons (plain and maskable), standalone display and a theme colour, so Chrome and Edge offer "Install" and phones "Add to home screen". The print view has the tab icon; the maintenance page carries it inline. No service worker: the site works online only. |

### 6.2 Key workflows

**W1 — Find and cook a recipe (anonymous)**

1. Open home; search or tap a tag/collection.
2. Open a recipe; choose a scale preset or enter servings.
3. Review smart notes (e.g. "4 cups cooked chicken ≈ 1 3/4–2 lb raw boneless"), tool suggestions if any.
4. Tap "Cook mode" (screen stays on, steps check off) or "Print".

**W2 — Add a recipe manually (Editor)**

1. Manage → New recipe.
2. Enter title, description, servings, times, tags (autocomplete).
3. Paste or type ingredients one per line; each line is parsed live and shown as chips (qty / unit / ingredient / prep) with a warning icon for low confidence.
4. Add steps (paste multi-line splits into steps); attach optional step images.
5. Upload finish image; review auto-detected allergens and nutrition; save as Draft or Publish.

**W3 — Import from URL (Editor)**

1. Manage → Import → URL; paste link; tick "Also copy the finished-dish image" (off by default).
2. App fetches safely, extracts, normalizes, and checks for duplicates.
3. Review screen: side-by-side parsed fields with warnings; edit inline; source credit is pre-filled and locked.
4. Save; land on the new recipe.

**W4 — Import from file (Editor)**

1. Manage → Import → File; drop a .md, .docx or .pdf (multiple Markdown files allowed in one go).
2. Parser detects sections (Ingredients, Steps/Directions/Method, Notes) from headings, lists and keywords.
3. Same review screen as W3; files with several recipes are split into separate drafts.

**W5 — Update kitchen inventory (Editor)**

1. Manage → My Kitchen; pick from presets ("Standard US spoon set", "Digital scale 1 g / 0.05 oz") or add a custom tool.
2. Retire a broken tool; inventory version increments.
3. Next time any recipe is opened, a dismissible suggestion banner lists improvements with "Show me", "Save to recipe" (Editor) and "Dismiss".

**W6 — Build a shopping list**

1. From a recipe, "Add to shopping list" with the current scale; repeat for other recipes.
2. Shopping list page merges and groups by store section; staples the recipes need wait under "Check before you buy" (Have it / Need it); "Check staples" walks the kitchen to restock.
3. In the store, tap to check off; print or copy as text.

**W7 — Back up and restore (Admin)**

1. Admin → Backups: see last run, next scheduled run, archive list with sizes.
2. "Back up now", or edit schedule and retention.
3. Restore: choose archive or upload → validation report → type the confirmation word → maintenance mode → pre-restore backup → restore → migrations → back online.

**W8 — Install, upgrade, uninstall (server shell)**

1. `sudo ./install.sh --port 5080` (prompts for anything missing).
2. Script checks OS, port, dependencies; installs; creates admin; starts service; prints the URL and a sample cloudflared ingress rule.
3. Upgrade: run the newer `install.sh`; it detects the install, backs up, swaps binaries, restarts, verifies health, and rolls back on failure.

**W9 — Check health and move to a bigger host (Admin)**

1. A Warning banner appears: "Data volume 84% full, about 41 days left at current growth".
2. Admin → Health shows space by category and the recommendation.
3. If moving: Back up now → copy the archive to the new host → `sudo ./install.sh --restore backup.tar.gz --bind <new IP> --port 5080` → point the tunnel's ingress at the new IP → verify → stop the old host.

**W10 — Improve a recipe with an AI assistant**

1. On a recipe, Export for AI → optionally "Why are you taking this to AI?": tick goals (e.g. Reduce garlic: a little; Increase filling: double), add what happened last time and constraints → review and edit the suggested prompt → Copy prompt + recipe.
2. Paste into the AI assistant; discuss and iterate there.
3. Copy the AI's final reply → Manage → Import AI response → paste → review the diff → Save as variant.

**W11 — Import a recipe card from a photo (Editor)**

1. Manage → Import → From photos → put each photo in its slot in reading order ("Photo 1 (front)", "Photo 2 (back)"; "Add another photo" for up to 4; Move up to reorder) → optionally type the recipe title ("Pecan Crescent Cookies") and name the source ("Grandma Ruth's card") → Read the photos.
2. Review: the photos sit above the form, every field is marked AI-parsed, and `[unclear]` lines and "Handwritten:" notes are listed; fix them and check the amounts against the photos.
3. Keep "Save the card photo with the recipe" ticked (or untick it) → Save.

## 7. Site layout

Three zones: public reading pages, `/manage` for editors, `/admin` for admins. The access column is the source of truth for SEC-10's endpoint test.

### 7.1 Global frame

- **Header:** logo/name (home link), search box (always visible), theme toggle, Sign in or user menu (Manage, Admin, account, Sign out). The shopping list is in the primary nav.
- **Primary nav (ADR 0047):** Home · Browse · Collections · Shopping list · Manage (editors only) · Admin (admins only), with icons. A side bar on desktop, an icon rail on tablets, a bottom tab bar on phones.
- **Footer:** app version, "Nutrition and allergen data are estimates", link to About.

### 7.2 Routes

| Route | Page | Access |
| --- | --- | --- |
| `/` | Home: search, recommended, recently added, collections, browse by tag | Anonymous |
| `/recipes` | Browse grid with filters and sort | Anonymous |
| `/recipes/{slug}` | Reading view (scale, units, suggestions, add to list) | Anonymous |
| `/recipes/{slug}/cook` | Cook mode | Anonymous |
| `/recipes/{slug}/print` | Print layout (accepts scale and unit query) | Anonymous |
| `/recipes/{slug}/export.md` and `/export.zip` | Markdown export at the view's scale; the zip adds images (ADR 0031) | Anonymous |
| `/recipes/export.zip`, `/collections/{slug}/export.zip` | Bulk export, one folder per recipe; readers get published recipes, editors drafts too; search rate limit (ADR 0031) | Anonymous |
| `/search?q=` | Search results with facets | Anonymous |
| `/tags/{slug}` | Recipes with a tag | Anonymous |
| `/collections`, `/collections/{slug}` | Collection index and detail | Anonymous |
| `/shopping`, `/shopping/{id}` | Lists; view, print, text/Markdown export and check off (POST `?handler=Check`: antiforgery, 120 a minute per IP) | Anonymous (per D-10, ADR 0028) |
| `/shopping/new`, `/shopping/{id}` editing handlers | Create, start again, add a recipe (from the recipe page) or item, remove, delete | Editor |
| `/shopping/{id}` `?handler=Staple` | Have it / Need it for a staple on the list (BR-44; antiforgery, the check-off rate limit) | Anonymous (ADR 0057) |
| `/shopping/{id}/staples` | Staples walk-through: recipe staples, then the rest by location; adds restock items (FR-SHOP-05) | Editor |
| `/manage/staples` | The household staples list: add, edit, remove; kitchen locations (FR-SHOP-05, BR-49) | Editor |
| `/manifest.webmanifest`, `/favicon.ico`, `/favicon.svg`, `/apple-touch-icon.png`, `/icons/*` | Web app manifest and icons (UX-15, ADR 0060) | Anonymous |
| `/manage/recipes/new`, `/manage/recipes/{id}/edit` | Recipe editor; on edit, photo handlers for the finish image, step photos and recipe-card photos (`CardPhoto`, `MoveCardPhoto`, `RemoveCardPhoto`, BR-145) | Editor |
| `/manage/import` | Import from a URL, pasted text or HTML, files including a recipe .zip (ADR 0024, ADR 0063) or photos when FR-IMP-13 applies (ADR 0058); imports waiting for review | Editor |
| `/manage/import/{id}/review` | Review an import in the editor form, then save or discard (ADR 0025); a photo import's photos through `?handler=Photo&n=` (ADR 0058); a zip import's images through `?handler=ZipImage&n=` (ADR 0063) | Editor |
| `/manage/kitchen` | Kitchen inventory: add, presets, retire, restore (W5) | Editor |
| `/manage/recipes/{id}/suggestions` | Dismiss or save a suggestion to the recipe (ADR 0017) | Editor |
| `/manage/recipes/{id}/cooked` | "I made this": last cooked and a measured yield (ADR 0019) | Editor |
| `/manage/tags`, `/manage/collections` | Tag and collection management | Editor |
| `/manage/conversions` | Densities, vague amounts, yield conversions | Editor |
| `/manage/trash` | Trash | Editor |
| `/admin` | Dashboard: backup status, disk, version, recent audit | Admin |
| `/admin/backups` | Backups, schedule, retention, restore | Admin |
| `/admin/users` | Users and roles | Admin |
| `/admin/settings` | Site name, defaults, proxy trust, rate limits | Admin |
| `/admin/audit` | Audit log | Admin |
| `/account/login`, `/account/logout`, `/account/2fa`, `/account/password` | Account | Anonymous (login) / signed in |
| `/account/login-2fa` | Second sign-in step (authenticator or recovery code, SEC-04); does nothing without the first step's short-lived cookie | Anonymous |
| `/account/theme`, `/account/preferences` | Save theme (FR-UI-01), unit system and default scale (FR-UI-02) to the profile; POST only | Signed in |
| `/health` | Liveness ("ok" only) | Anonymous |
| `/media/{id}`, `/media/{id}/thumb` | Image delivery (WebP). Anonymous for images of published recipes; other images need Editor, else 404 (ADR 0022) | Anonymous |
| /recipes/{slug}/export-ai, /collections/{slug}/export-ai, /recipes/export-ai | Export for AI (goal picker, include-inventory option, download or copy); GET only; readers get published recipes; collection and all share the search rate limit (ADR 0033) | Anonymous |
| /manage/import/ai-response | Paste or upload AI reply (or a recipe .zip with images, ADR 0063), diff, save as variant (draft by default), publish it, or replace the original (ADR 0033); a zip's images through `?handler=ZipImage&zip=&block=&n=` | Editor |
| /docs/recipe-md.schema.json | JSON Schema for recipe-md v1 front matter (FR-EXP-06), a static file | Anonymous |
| /admin/health | Health and capacity dashboard, maintenance actions; Python switch and site-reader switch (ADR 0059) | Admin |
| /health/ready | Readiness: 200 OK or Warning, 503 Critical (no details) | Anonymous |
| /setup | First run: create admin or restore from backup | Setup token, only before first admin (SEC-15) |
| /manage/nutrition | Unmatched ingredients, mapping, custom foods from labels | Editor |
| `/manage/recipes/{id}/nutrition` | A recipe's nutrition: how each line counted, a manual panel, allergen overrides (ADR 0035, 0036) | Editor |
| /admin/ai | AI parser settings, test connection, image-capable flag and image test (ADR 0058), usage log and cap | Admin |
| /admin/nutrition-data | USDA dataset version and refresh upload | Admin |
| /admin/step-review | Recipes the one-time step review listed (BR-141): open, Done, Clear all | Admin |

### 7.3 Recipe page anatomy (desktop, top to bottom)

1. Breadcrumb, title, rating, tags, allergen badges; Edit and Nutrition (editors) at the right.
2. Finish image (left) beside description, servings and times as small stat tiles, source credit (right).
3. Actions: Cook mode (primary), Print, exports, I made this (editors). Toolbar card: scale presets, custom factor, target servings, units (US/metric/weight), scale from what I have, fit to container. Add to shopping list.
4. Suggestion banner (only when FR-TOOL-04 applies).
5. Two columns: Ingredients (grouped, checkable, smart notes under lines) | Steps (numbered, step images inline, timers).
6. Notes, Nutrition panel (per serving + source + completeness), source block with link.

## 8. Database design

SQLite via EF Core 10 with code-first migrations applied at startup. Images live on disk; the database stores metadata and paths.

### 8.1 Conventions

- `PRAGMA journal_mode=WAL`, `foreign_keys=ON`, `busy_timeout=5000`; one writer at a time is fine for household load.
- Integer primary keys; `Slug` columns unique; all tables have `CreatedAt`, `UpdatedAt` (UTC, ISO-8601) and, where edited by users, `CreatedById`/`UpdatedById`.
- Quantities are stored as `REAL` plus an optional rational text (`"3/4"`) to preserve exact fractions from source; conversions run in `decimal` in code.
- Soft delete via `DeletedAt` on Recipe only; global query filter hides deleted rows.
- Optimistic concurrency via a `Version` integer on Recipe, Collection, ShoppingList.
- Enumerations stored as text for readable backups.

### 8.2 Recipe aggregate

| Table | Key columns | Notes |
| --- | --- | --- |
| Recipe | Id, Slug, Title, Description, Servings, ServingsMax, ServingsEstimated, YieldText, YieldAmount, YieldUnitId, YieldSource (Measured/Entered/Estimated), FinishedDensityGPerMl, PanShape, PanWidth, PanLength, PrepMinutes, PrepMinutesMax, CookMinutes, CookMinutesMax, TotalMinutes, TotalMinutesMax, IsPrecision, Status (Draft/Published), SourceType (Manual/Web/File/Personal), SourceUrl, SourceName, SourceAuthor, SourceImportedAt, FinishImageId, ParentRecipeId, Notes, Rating, LastCookedAt, InventoryVersionSeen, Version, DeletedAt, DeletedById | Root entity. FinishImageId arrives with images in M4 (ADR 0009). Pan is one field, prefilled from the steps (ADR 0020). |
| IngredientGroup | Id, RecipeId, Name, SortOrder | "For the sauce". Optional. |
| RecipeIngredient | Id, RecipeId, GroupId, SortOrder, RawText, Quantity, QuantityMax, QuantityText, UnitId, Name, FoodId, Preparation, State (raw/cooked/…), IsOptional, Note, ParseConfidence, Measure (Auto/Weight/AsWritten, BR-122) | RawText always kept (BR-04). Name is the parsed ingredient text, kept whether or not a Food matches (ADR 0009). FoodId is set on save by exact name or alias, and by a startup pass for unlinked lines; null when nothing matches (ADR 0013). |
| Step | Id, RecipeId, SortOrder, Title, Text, ImageId, SectionName, TimerSeconds | Title is an optional step heading (ADR 0015). Timer parsed from text. A step photo follows its step across edits: same text, else same position (ADR 0023). |
| RecipeCardImage | Id, RecipeId, Position, ImageId | FR-IMP-13, ADR 0058: photos kept from a photo import or added in the editor (BR-145), in order (Position 0, 1, … kept without gaps); shown under the source, opened with the recipe's image rule (ADR 0022), deleted with the recipe. |
| Image | Id (32 random hex), StoragePath, ContentType, Width, Height, Bytes, ThumbBytes, Sha256, AltText, SourceUrl, CreatedAt, CreatedById | Shared by finish and step images. WebP at most 2400 px plus a 640 px thumbnail under `<data>/media`; unused images are deleted after 24 hours (ADR 0022). |
| RecipeTag | RecipeId, TagId | Composite PK. |
| RecipeSlugAlias | Slug (PK), RecipeId, CreatedAt | Earlier published slugs; redirect to the current one (BR-02, ADR 0008). |
| Tag | Id, Name, NormalizedName, Slug, TagType | Unique on NormalizedName (trimmed, spaces collapsed, Unicode-normalized, lower case). |
| Collection | Id, Name, NormalizedName, Slug, Description, SortOrder, Version | Custom lists. Unique on NormalizedName. |
| CollectionRecipe | CollectionId, RecipeId, SortOrder |  |
| NutritionFacts | RecipeId + Source (PK; Manual or Imported), Calories, FatG, SatFatG, CholesterolMg, SodiumMg, CarbsG, FiberG, SugarG, ProteinG, UpdatedAt, UpdatedById | Per serving. Calculated values are worked out on view, not stored (ADR 0035). |
| RecipeAllergen | RecipeId + Allergen (code as text) + Origin (Auto/Manual) (PK), Status (Contains/MayContain/NotPresent), UpdatedAt | Auto rows are rewritten on save; manual rows survive re-detection (ADR 0036). |
| RecipeSuggestionState | RecipeId, SuggestionKey, Status (Dismissed/Applied), InventoryVersion, At | FR-TOOL-05. |
| RecipeSearch | FTS5 virtual table: Title, Description, Ingredients, Steps, Tags, Notes | Maintained by triggers or the save pipeline. |

### 8.3 Measurement knowledge base

| Table | Key columns | Notes |
| --- | --- | --- |
| Unit | Id, Code, Name, PluralName, Aliases, Kind (Volume/Mass/Count/Vague/Temperature/Length), System (US/Metric/Either), ToBase (ml or g), IsVague | Seeded; editable for Vague only. |
| Food | Id, Name, NormalizedName, PluralName, Category, Form (Dry/Liquid/Fat/Other), DensityGPerMl, DefaultPurchaseUnitId, PackageSize, PackageUnitId, PackageName, StoreSection, FdcId, NutrientRefId, IsPantryStaple, Source (Usda/Custom), SourceNote | Ingredient catalogue. Seeded once from USDA public-domain data (ADR 0013); unique on NormalizedName. Form decides weight-first for non-precision recipes (BR-22, ADR 0018). |
| FoodAlias | Id, FoodId, Alias, NormalizedAlias | "AP flour" → all-purpose flour. Unique on NormalizedAlias. |
| Allergen codes | milk, egg, fish, shellfish, treenuts, peanuts, wheat, soy, sesame, gluten | Fixed in code (ADR 0036); no Allergen or FoodAllergen table: word rules read food names. |
| YieldConversion | Id, FoodId, FromState, ToState, FromUnitKind, Ratio, RatioMax, PreparedDensityGPerMl, Basis, Source, SourceNote | Ratio–RatioMax: grams bought per gram prepared. PreparedDensityGPerMl weighs a volume of the prepared food (e.g. cooked chicken, cups → g). |
| SeedRun | Name, AppliedAt | One row per seed applied at startup, so a seed runs once (ADR 0013). |
| NutrientRef | Id, FdcId (unique), Source (Usda/Custom), DataType, Description, NormalizedDescription, Category, DatasetVersion, RemovedInVersion, DensityGPerMl, PortionsJson, per-100 g nutrient columns | Bundled USDA SR Legacy (D-06, ADR 0034); custom rows from labels. Food.NutrientRefId (an editor mapping) wins over Food.FdcId (BR-54). |
| NutrientDataset | Id, Version, FileSha256, Foods, Added, Updated, Removed, AppliedAt, AppliedBy | Each dataset applied; the newest is current (FR-NUT-05, AC-58). |

### 8.4 Kitchen inventory

| Table | Key columns | Notes |
| --- | --- | --- |
| KitchenTool | Id, Name, ToolType (MeasuringSpoon/MeasuringCup/LiquidMeasure/Scale/Thermometer/Appliance/Pan/Container), QuantityOwned, DefaultFillPct, CapacityAmount, CapacityUnitId, ResolutionAmount, ResolutionUnitId, SupportedUnits, PanShape, PanWidth, PanLength, IsActive, AddedAt, RetiredAt | Scale stores supported units and resolution. |
| InventoryVersion | Id (single row), Version, ChangedAt | BR-30. |
| InventorySnapshot | Version (PK), ToolsJson, CreatedAt | Active tools at each version; suggestions diff against it (ADR 0017). |

### 8.5 Shopping, imports, admin

| Table | Key columns | Notes |
| --- | --- | --- |
| ShoppingList | Id, Name, CreatedById, CreatedAt, UpdatedAt, FinishedAt | FinishedAt starts the 15-minute undo window, then the list is deleted (ADR 0028). |
| ShoppingListRecipe | Id, ShoppingListId, RecipeId (null once purged), Title, Scale, AddedAt | BR-42 (ADR 0029). |
| ShoppingLine | Id, ShoppingListId, ListRecipeId (null for a manual or restock item), Name, Kind, Amount, AmountMax, CountUnit, FoodId, RawText, Position, IsStaple (BR-48), IsRestock, Section (BR-45) | Amounts in base units (ml, g, count), purchase state for yield conversions (AC-35); merged on view by `ShoppingRules` (ADR 0029). |
| ShoppingCheck | ShoppingListId, ItemKey, CheckedAt | A tick per merged item ("f:{foodId}" or "n:{name}"). |
| ShoppingStapleCheck | ShoppingListId, ItemKey, Answer (Have/Need), At | BR-44. |
| Staple | Id, FoodId (null for a household item), Name, NormalizedName (unique), Location, Restock, Section, LastRestockedAt, CreatedAt | FR-SHOP-05, ADR 0057. A food is a staple when Food.IsPantryStaple is set; this row holds its details. |
| ShoppingListName | Id, Name, NormalizedName, LastUsedAt | Remembered names for "Start again" (ADR 0028). |
| ImportJob | Id, BatchId, SourceKind (Url/Paste/Markdown/Text/Docx/Pdf/Photo/Zip), SourceRef, Status (Review/Saved/Discarded), RawPath, ParsedJson, WarningsJson, ImageUrl, CopyImage, PhotoCount, KeepPhotos, DuplicateOfRecipeId, CreatedRecipeId, CreatedById, CreatedAt, UpdatedAt | One job per recipe found; a file's recipes share a BatchId. Jobs and raw payloads (`<data>/imports`) kept 30 days (FR-IMP-08, ADR 0024/0025). A photo import keeps `photo-<n>.jpg` (the copy sent, SEC-48) and `photo-<n>.webp` (SEC-52) in its batch folder (ADR 0058). A zip import (FR-IMP-14) keeps each recipe file as its raw payload and its re-encoded images as `zip-<n>.webp`; KeepPhotos is "Save the images from the zip". An Import AI response zip has a batch folder with no job, holding `blocks.json` and its images (ADR 0063). |
| AspNet\* tables | Identity users, roles, claims, tokens | Standard Identity schema. |
| UserPreference | UserId, Theme, Units, DefaultScale | Units: as written, US, metric or weight (ADR 0014). |
| AuditEntry | Id, At, UserId, UserName, Action, EntityType, EntityId, Ip, DetailsJson | Append-only. UserName keeps the email (or "system", "anonymous", "cli:&lt;user&gt;") when an account is deleted; details hold changed property names, never values (ADR 0041). |
| BackupRecord | Id, Kind (Manual/Scheduled/PreRestore/PreUpgrade), ScheduleId, StartedAt, CompletedAt, DestinationFolder, FileName, Bytes, Sha256, Encrypted, KeyFingerprint, Status (Running/Succeeded/Failed), Error, StartedBy, DeletedAt | The path is DestinationFolder + FileName. DeletedAt is set when retention or an Admin removes the file; the row stays as history (ADR 0037). |
| AppSetting | Key, Value | Schedule, retention, site name, defaults; the one-time step review's record and list (BR-141). |
| StorageSnapshot | Id, TakenAt, DbBytes, WalBytes, FreePages, MediaBytes, ImportBytes, BackupBytes, LogBytes, DataVolumeTotal, DataVolumeFree, BackupVolumeTotal, BackupVolumeFree | One per day; kept 400 days. Drives growth chart and projection. |
| HealthCheckResult | Id, CheckName, RanAt, Status, Message, DurationMs | Latest per check shown on dashboard; 90 days history. |
| AiGoalTemplate | Id, Key, Name, DetailsSchemaJson, InstructionTemplate, IsBuiltIn, IsActive, SortOrder | Seeded with the goal catalogue (4.9); built-ins can be edited or reset. |
| AiPromptHistory | Id, RecipeId, GoalsJson, PromptText, IncludedInventory, CreatedAt, CreatedById, ResultVariantId | Saved when an Editor generates a prompt; links to the variant created from the AI reply. |
| BackupSchedule | Id, Name, Cron, DestinationFolder (config entry), KeepLast, KeepDaily, KeepWeekly, KeepMonthly, IsEnabled, LastRunAt, NextRunAt, RetryAttempt, NextRetryAt, CreatedAt, UpdatedAt | One row per schedule; DestinationFolder must match an allowed folder at save and at run time; retention reads only its own BackupRecord rows. Retention is four columns (ADR 0037). |

An ER diagram will be generated from the EF model in the repo (`docs/erd.md`, Mermaid) so it never drifts from code.

## 9. Technical architecture

One ASP.NET Core 10 process, server-rendered, listening on an install-time IP and port behind cloudflared (on the same host or in its own container), with SQLite and image files in a single data directory.

```mermaid
flowchart LR
  B["Browser<br/>phone, tablet, Mac"] --> E["Cloudflare edge<br/>TLS + Access"]
  E --> T["cloudflared<br/>own LXC or same host"]
  T --> K
  subgraph H["App host (VM or LXC) - systemd service recipewarden"]
    K["Kestrel<br/>bind IP:PORT set at install"] --> W["Web<br/>Razor Pages + htmx, auth"]
    W --> C["Core domain<br/>scaling, units, parsers"]
    W --> I["Infrastructure<br/>EF Core, image store, SafeFetcher,<br/>backup + health services"]
    C --> I
    I --> DB[("SQLite<br/>WAL, FTS5")]
    I --> M["Image files"]
    I --> LB["Local backups"]
  end
  I -- "HTTPS, SSRF-guarded" --> R["Recipe websites"]
  I -. "optional, off by default" .-> AI["AI provider<br/>Claude API or local model"]
  I --> N["NAS share<br/>allowed folder, mount checked"]
```

Inbound requests only arrive through cloudflared to Kestrel on its configured IP and port, which accepts connections only from the tunnel host; the only outbound calls are guarded recipe imports and, when enabled, the optional AI parser.

### 9.1 Stack

| Concern | Choice | Licence |
| --- | --- | --- |
| Runtime | .NET 10 (LTS), C# 14, nullable on | MIT |
| Web | ASP.NET Core Razor Pages + htmx (served locally) + small vanilla JS modules | MIT / BSD |
| Data | EF Core 10 + Microsoft.Data.Sqlite, FTS5 | MIT |
| Auth | ASP.NET Core Identity (cookies, TOTP) | MIT |
| HTML parsing (URL import) | AngleSharp | MIT |
| Markdown | Markdig | BSD-2 |
| Word | DocumentFormat.OpenXml | MIT |
| PDF text | PdfPig (UglyToad.PdfPig) | Apache-2.0 |
| Images | SkiaSharp (D-11), with SkiaSharp.NativeAssets.Linux.NoDependencies so no OS packages are needed | MIT |
| Sanitizing | HtmlSanitizer | MIT |
| Scheduling | Cronos + a hosted BackgroundService | MIT |
| Logging | Serilog (journald/console + rolling file) | Apache-2.0 |
| Tests | xUnit v3, Shouldly, NSubstitute, Verify (snapshots), WebApplicationFactory, Playwright for .NET, coverlet | MIT / Apache-2.0 |
| AI parser (optional) | Plain HttpClient against the Claude Messages API and OpenAI-compatible chat completions; provider behind an IAiRecipeParser interface | — |
| Python adapters (ADR 0051) | Bundled CPython 3.13 (python-build-standalone) running `rw_worker` as a short-lived process: ingredient-parser-nlp (FR-NUT-07, FR-IMP-11), recipe-scrapers (FR-IMP-12, M10); locked with uv | PSF / MIT; dependencies permissive except two unmodified MPL-2.0 packages (ADR 0053) |

All libraries are permissively licensed (the Python exception is ADR 0053); avoid packages that moved to commercial licences for assertions or mocking.

### 9.2 Solution structure

```text
recipewarden/
  src/
    RecipeWarden.Core/            domain model, business rules, measurement engine, scaling, display planner (no I/O)
    RecipeWarden.Importers/       URL, Markdown, Docx, PDF parsers -> canonical recipe; ingredient line parser; optional AI parser
    RecipeWarden.Infrastructure/  EF Core, migrations, file store, safe HTTP fetcher, backup service, health monitor, nutrition calc
    RecipeWarden.Web/             Razor Pages, htmx partials, auth, middleware, static assets
    RecipeWarden.Cli/             admin create, backup, restore, health, apply-config, python-selftest, import-compare
  python/                         rw_worker (ADR 0051): uv project, network guard, contract v1, commands; pytest; licence lists
  tests/
    RecipeWarden.Core.Tests/
    RecipeWarden.Importers.Tests/   (fixture corpus of real-world pages and files)
    RecipeWarden.Infrastructure.Tests/
    RecipeWarden.Web.Tests/         (integration: endpoints, auth matrix, CSRF, headers)
    RecipeWarden.Cli.Tests/
    RecipeWarden.E2E.Tests/         (Playwright: key workflows W1-W10)
    contracts/                      (worker request/response fixtures shared by pytest and xUnit; corpus disagreements)
  deploy/
    install.sh  uninstall.sh  recipewarden.service  cloudflared-example.yml  fstab-nas-example
  docs/
    spec.md  traceability.md  erd.md  deployment-guide.md  adr/
  .github/workflows/ci.yml  build.yml  dependabot.yml
  Directory.Build.props  Directory.Packages.props  CLAUDE.md
```

### 9.3 Import pipeline

1. **Acquire** — safe fetcher (SEC-40–43; a browser-like User-Agent, ADR 0024), pasted text or saved HTML when a site refuses (ADR 0024), or upload validator (SEC-50–53), or photos for the AI parser (FR-IMP-13: upload validator, then SEC-48 re-encoding; they go straight to the AI, D-13). Runs in the request; nothing in the background.
2. **Extract** — format-specific extractor produces a raw recipe: title, text blocks, ingredient lines, step lines, images, metadata. URL order: JSON-LD `Recipe` → microdata → heuristics (headings containing Ingredients / Directions / Method / Instructions).
3. **Normalize** — ingredient line parser (quantity incl. unicode fractions and ranges, unit via alias table, food via catalogue + fuzzy match, preparation, optional), ISO-8601 durations to minutes, servings from `recipeYield`.
4. **Enrich** — allergen detection, nutrition (imported or calculated), tag suggestions from keywords and `recipeCategory`/`recipeCuisine`.
5. **Review** — ImportJob stores the result; review page shows warnings; user saves.

### 9.4 Measurement engine

Pure, deterministic code in Core, and the most heavily tested part of the system.

- **Normalize** every amount to a base quantity: ml (volume), g (mass), count, or vague.
- **Scale** by factor (BR-20).
- **Convert** state if a yield conversion applies (BR-26) and kind if density and preference allow (BR-22, BR-23).
- **Plan** the display: search combinations of active tools (greedy by largest tool, max 3 fills, within tolerance BR-21); prefer fewer fills, then smaller error; fall back to the nearest fraction if nothing fits.
- **Explain**: every plan carries the original amount, the error %, and the reason, used for tooltips and suggestions.
- Suggestions (FR-TOOL-04) are generated by diffing the plan made with the inventory snapshot at `InventoryVersionSeen` against the current inventory, in memory on each view (ADR 0017).

### 9.5 Deployment and installer

| Item | Location |
| --- | --- |
| Binaries | `/opt/recipewarden/releases/<version>-<time>/{web,cli,python}` + `current` symlink (3 kept, for rollback); `python/` is the bundled CPython and worker (ADR 0051), root-owned and read-only |
| Config | `/etc/recipewarden/appsettings.Production.json` |
| Data | `/var/lib/recipewarden/{db,media,imports,backups,keys}` |
| Logs | journald + `/var/log/recipewarden/` |
| Service | `recipewarden.service`, user `recipewarden`, `Restart=on-failure` |

One command installs or upgrades (ADR 0007, docs/install.md): `curl -fsSL https://github.com/<owner>/recipewarden/releases/latest/download/install.sh | sudo bash`, or `…/releases/download/<tag>/install.sh | sudo bash -s -- --version <tag>` for a specific (e.g. development) build. `install.sh` resolves the release through the public GitHub API, downloads the package and `SHA256SUMS.txt`, and refuses a checksum mismatch.

`install.sh` flags: `--version`, `--channel auto|release|dev`, `--package <file>`, `--port`, `--bind`, `--trusted-proxy`, `--allowed-ips`, `--data-dir`, `--backup-dir`, `--admin-email`, `--admin-password-file`, `--yes`, `--unattended`, `--no-start`, `--no-firewall`, `--reconfigure`, `--uninstall [--purge]`, `--restore <archive>` with `--restore-kit <file>` and `--restore-passphrase-file <file>` (M7, ADR 0040), `--framework-dependent` (later). Steps: require root, a supported OS and systemd → check the port from `/proc/net/tcp` (suggest the next free one) → download and verify → install missing packages (ICU, CA certificates) → create user and directories with permissions → unpack the release to `/opt/recipewarden/releases/<version>-<time>/` → on upgrade, stop and copy the database to `backups/pre-upgrade-<time>/` → write settings (new installs) → point `current` at the release, install the unit and the backup drop-in (`apply-config`) → start and poll `/health` → create the first admin → keep the three newest releases → print the URL and the cloudflared ingress example. An upgrade that fails health rolls back to the previous release automatically.

Settings: `/etc/recipewarden/appsettings.Production.json` belongs to the server owner and is never overwritten; `/etc/recipewarden/network.json` (Kestrel URL, `Network:TrustedProxies`, `Network:AllowedSourceIps`) is written by the installer and `--reconfigure`, and may be edited by hand followed by a service restart. The app and CLI load both. `/usr/local/bin/recipewarden` runs CLI commands as the service user (root only for `apply-config`).

Network flags: `--bind <ip>` (the installer lists this host's IPv4 addresses to pick from), `--trusted-proxy <ip>[,<ip>]` (the cloudflared host; defaults to the bind IP when loopback), `--allowed-ips <ip|cidr>[,…]` (extra direct-access sources), `--reconfigure` (change any of these, or the port, on an existing install; rewrites config and firewall rules, then restarts).

| Tunnel location | `--bind` | `--trusted-proxy` | cloudflared ingress `service` |
| --- | --- | --- | --- |
| Same host | `127.0.0.1` | `127.0.0.1` | `http://localhost:5080` |
| Own container or VM (e.g. Proxmox LXC) | host IP, e.g. `192.168.1.15` | tunnel container IP | `http://192.168.1.15:5080` |

Server-side commands (installer, upgrade, download, restore) use only tools present on a minimal Debian/Ubuntu host: bash, coreutils, curl, tar and sha256sum. Nothing on the server needs the GitHub CLI, git or a GitHub account: release files are downloaded with plain `curl` from the public repository's releases (ADR 0005).

The app host should have a static IP or DHCP reservation, since both the tunnel ingress rule and the bind address depend on it. Traffic between the tunnel container and the app host is plain HTTP on the LAN; TLS ends at Cloudflare.

Restore at install: `--restore <archive>` validates the archive before touching anything, installs, restores data and users, applies migrations, keeps the new host's network settings (BR-64), and skips admin creation. Without `--restore`, the installer prints a one-time setup token and the URL of `/setup`, where the first admin is created or a backup is uploaded. The CLI offers the same at any time: `recipewarden restore <archive>` and `recipewarden health` (prints the health summary for SSH use).

### 9.6 Backups

A hosted service evaluates the cron schedule every minute. A run uses the SQLite online backup API into a temp file, verifies `integrity_check`, adds media, config and `manifest.json`, writes `backup-YYYYMMDD-HHMMSS.tar.gz`, records SHA-256, encrypts it, checks that the destination is mounted (FR-BKP-12), writes it atomically to the schedule's allowed folder, then applies retention (BR-61). CI restores a fresh backup into a clean instance on every build (NFR-07).

**Health monitor.** A second hosted service takes the daily storage snapshot, runs the database quick/integrity checks, measures each volume with `DriveInfo` on the real mount points of the data and backup directories, evaluates BR-80–85, stores results, and posts to the optional webhook on status change. The health page renders the 90-day growth as a chart drawn server-side (no third-party scripts, NFR-09).

#### 9.6.1 Backup destinations (adopted from PennyWarden)

The app never mounts or connects to remote storage. The server owner makes a share visible as an ordinary folder; the app writes only to folders the owner allowed. Two things must both be true for a backup to land: the OS can see and write the folder, and the systemd sandbox allows writes there (`ProtectSystem=strict` makes everything else read-only).

Config (JSON in `/etc/recipewarden/appsettings.Production.json`; PennyWarden uses TOML, same meaning):

```json
"Backup": {
  "AllowedFolders": [ "/var/lib/recipewarden/backups", "/mnt/nas/recipewarden" ]
}
```

Drop-in written by `sudo recipewarden apply-config`:

```ini
# Written by "recipewarden apply-config" from Backup:AllowedFolders - don't edit
[Service]
ReadWritePaths="-/var/lib/recipewarden/backups"
ReadWritePaths="-/mnt/nas/recipewarden"
```

The leading `-` lets the service start when a share is not mounted. The installer's `--backup-dir` adds its folder to the list and runs the same command.

**Server owner setup** (goes in docs/deployment-guide.md):

1. Create the mount point: `sudo mkdir -p /mnt/nas/recipewarden`.
2. Mount the share owned by the service account, e.g. `/etc/fstab`: `//nas/backups/recipewarden /mnt/nas/recipewarden cifs credentials=/etc/recipewarden-nas.cred,uid=recipewarden,gid=recipewarden,file_mode=0600,dir_mode=0700,_netdev,nofail,x-systemd.automount 0 0` (credentials file 0600 root). For NFS, make the export writable by the service UID.
3. Add the folder to `Backup:AllowedFolders` (a folder deliberately on the server's disk goes in `Backup:LocalFolders`).
4. Apply: `sudo recipewarden apply-config`; it lists each folder's mount and warns if one is not mounted.
5. In the app: create a schedule, choose the folder, press Test, save, and Run now once.

No marker file is needed (FR-BKP-12, ADR 0064).

If the share was mounted after the service started and Test reports "Read-only file system", restart the service. Off-site copies (e.g. Synology Hyper Backup to another NAS) are configured outside the app.

### 9.7 Markdown exchange format (recipe-md v1)

Used for export and for lossless re-import (FR-EXP-02, FR-IMP-04). Optional front-matter keys keep every editable field: `total_minutes`, `precision: true`, `pan`, `finished_density`; servings and times may be ranges written "6-8". Several recipes may follow each other in one file, each with its own front matter. The reader and writer are in Core (ADR 0025). An optional "## Changes" section after Notes is accepted on import (written by AI assistants per BR-95) and is stored in the variant's notes. Image lines (`image:` and `![…](path)` under a step) are read on import and used when the file comes in a .zip that holds the images (FR-IMP-14, BR-137).

```markdown
---
format: recipe-md/1
title: Chicken Tortilla Soup
slug: chicken-tortilla-soup
servings: 6
yield: about 10 cups
prep_minutes: 15
cook_minutes: 40
tags: [dinner, soup, cold weather]
allergens: [milk]
image: images/finish.jpg
source:
  type: web
  name: Example Kitchen
  author: Jane Doe
  url: https://example.com/chicken-tortilla-soup
  imported: 2026-11-17
nutrition:
  source: calculated
  completeness_pct: 92
  per_serving: { calories: 410, fat_g: 14, saturated_fat_g: 5, cholesterol_mg: 95, sodium_mg: 890, carbs_g: 38, fiber_g: 6, sugar_g: 7, protein_g: 32 }
scale: 1
---

# Chicken Tortilla Soup

One-paragraph description.

## Ingredients

### For the soup
- 1 1/2 lb boneless chicken breast
- 2 cups diced yellow onion
- 1 pinch cayenne (optional)

## Steps

1. Brown the chicken...
   ![Step 1](images/step-01.jpg)
2. **Soften the onion:**
   Add the onion and cook **until soft**...

## Notes

Free text.

## Source

[Example Kitchen](https://example.com/chicken-tortilla-soup) by Jane Doe
```

### 9.8 Testing strategy

| Layer | What | Tooling |
| --- | --- | --- |
| Unit | Business rules, measurement engine (property-based checks: scaling then unscaling returns the original within tolerance), parsers | xUnit, Shouldly |
| Snapshot | Parser output for a corpus of saved pages and files; Markdown export | Verify |
| Integration | Every endpoint against an in-memory host: auth matrix, antiforgery, headers, CSP, SSRF block list, upload validation, backup/restore round-trip | WebApplicationFactory, temp SQLite |
| End-to-end | W1–W7 in Chromium, both themes, phone and desktop sizes; accessibility scan | Playwright |
| Installer | `install.sh` run in Debian and Ubuntu containers: install, upgrade, uninstall; `python-selftest` after each (AC-107) | GitHub Actions + Docker |
| Python worker (ADR 0051) | Unit and contract tests (`tests/contracts`, shared with xUnit), licence and source-build checks; .NET tests against a fake worker for faults and the real one end to end (never skipped) | pytest, ruff, pip-audit; xUnit |

Rules: tests are written with or before the code; every bug fix adds a failing test first; no test is skipped or deleted to make a build pass; coverage gates per NFR-06.

Speed (ADR 0006, docs/testing.md): test projects run at the same time and test classes in parallel on every core; test databases are migrated once per test process and copied; E2E workers each get their own app instance; CI runs independent jobs side by side behind one aggregate required check, `test`.

### 9.9 CI/CD (public repository)

The repository is public (ADR 0005): GitHub-hosted Actions minutes are free and release files are downloadable with plain `curl`. Actions artifacts, caches and Packages share one storage pool; keep runs short anyway (target under 8 minutes).

- Branch flow (ADR 0004, docs/branching.md): `feature/*` → `develop` → `main`; `hotfix/*` → `main`, then back-merged into `develop`. A `promotion-rules` check enforces the flow, and that a version reaching `main` is unreleased and has a CHANGELOG section.
- `ci.yml` on feature/hotfix pushes and every PR into `develop` or `main`: promotion rules → restore (NuGet cache) → build (warnings as errors) → all unit, integration and E2E tests (Playwright browsers cached) → coverage gate → vulnerable-package check → gitleaks → installer container tests. Target under 8 minutes.
- The `python worker` job (ADR 0051, SEC-95): ruff, pytest with an 85% coverage gate, licences (ADR 0053) and source builds, pip-audit; `build-test` sets up the worker for the real-worker tests, and `package` bundles a pinned CPython (uv-verified).
- `build.yml` on pushes to `develop` and `main`: build the self-contained linux-x64 package (and arm64 when added), smoke-test it, and publish it with `install.sh` + SHA-256: `develop` → pre-release `v<version>-dev.<run>` for the test host (newest 3 kept); `main` → release `v<version>`.
- Workflow-run artifact retention 1 day (7 for hand-run builds); releases kept.
- `ci.yml` jobs run side by side; the aggregate job `test` is the one required check (ADR 0006).
- Rulesets on `main` and `develop`: PR required, the `test` check must pass on an up-to-date branch, no force pushes or deletions.
- Never register a self-hosted runner: on a public repository, pull requests from forks could run code on the home lab.

### 9.10 Delivery phases

1. **M0 Foundations** — repo, solution, CI, analyzers, Identity, layout/theme, health, installer skeleton.
2. **M1 Recipes** — model, migrations, manual CRUD, ingredient parser, reading view, search, tags, collections. Text only: images in M4; "free of" filter (BR-53) in M6 (ADR 0009).
3. **M2 Measurement** — units, densities, scaling, vague amounts, yield conversions, °F/°C; tag picker and step headings (ADR 0012, 0015, 0016).
4. **M3 Kitchen** — inventory, versioning, suggestions, display planner (FR-MEAS-02, AC-32, AC-33), container scaling (FR-SCL-04/05/06, AC-37–39), pan-size alternatives (FR-MEAS-07) (ADR 0012).
5. **M4 Import** — finish and step images (upload, `/media/{id}`), safe fetcher, JSON-LD/heuristic URL import, paste fallback, Markdown, Docx, PDF, review, duplicates (ADR 0022 to 0026).
6. **M5 Output** — print, Markdown export (single, zip with images, bulk), cook mode, shopping lists (ADR 0027 to 0032).
7. **M5b AI exchange** — Export for AI, the recipe-md JSON Schema, AI-response import as a variant (ADR 0027, ADR 0033; FR-EXP-08 deferred).
8. **M6 Nutrition and allergens** — bundled SR Legacy data, calculated nutrition, imported and manual panels, allergen detection and overrides, the "free of" filter, the unmatched report, mapping, label foods, and the `nutrition-import` CLI. The upload page for a newer dataset is M7; AI mapping suggestions (FR-NUT-06) are M8 (ADR 0034 to 0036).
9. **M7 Operations** — backups, schedule, retention, encryption and recovery kit, restore (ad hoc, CLI and at install), `/setup`, audit, users, settings, health and capacity dashboard, `/admin/nutrition-data`, installer restore, pre-upgrade backup and firewall rule (ADR 0037 to 0041). TOTP, `/account/password` and `/admin/ai` are M8.
10. **M8 Hardening** — optional AI parser (FR-IMP-09/10, FR-NUT-06, ADR 0026, 0042), TOTP, `/account/password`, common-password list, remember me and the sign-in rate limit (ADR 0043), home recommendations FR-HOME-02 (ADR 0044), security test pass, accessibility pass and performance at 5,000 recipes (ADR 0045), v1.0 release (ADR 0046).
10b. **M8b Photo import** (ADR 0058) — FR-IMP-13, BR-128 to BR-131, SEC-48: vision requests in AiProtocol for both providers, image-capable flag and image test on /admin/ai, photo upload and review, recipe-card images, W11. Built before M9 (owner, 2026-11-24).
11. **M9 Python foundation and ingredient intelligence** (ADR 0051 to 0054) — bundled Python runtime and worker with CI and packaging, local mapping suggestions (FR-NUT-07), a second opinion on imported ingredient lines (FR-IMP-11), worker health and the Admin switch (FR-OPS-06), and `recipewarden import-compare` to measure M10; Foundation Foods and FNDDS ship with SR Legacy (ADR 0052); Ubuntu 22.04 dropped (ADR 0054).
12. **M10 Site-specific URL scrapers** (ADR 0059) — FR-IMP-12 (BR-117), built behind an Admin switch that starts off (owner, 2026-11-24); turned on once `import-compare` shows a gain.

## 10. Requirements traceability

This matrix seeds `docs/traceability.md` in the repo. Test classes are named after requirement IDs (e.g. `FR_SCL_01_ScalingTests`) and tagged with `[Trait("Req", "FR-SCL-01")]`, so CI can print coverage per requirement and fail if any Must requirement has no test.

| Requirement | Rules | Design elements | Test suites | Acceptance |
| --- | --- | --- | --- | --- |
| FR-REC-01/02 | BR-01, BR-02, BR-06 | Recipe aggregate (8.2); `/manage/recipes/*` | Core.Tests RecipeRules; Web.Tests RecipeEditor; E2E W2 | AC-01, AC-02 |
| FR-REC-03 | BR-04 | IngredientLineParser (9.3) | Importers.Tests IngredientLine (corpus) | AC-03 |
| FR-REC-04 | BR-05 | Recipe.DeletedAt; `/manage/trash` | Web.Tests Trash | AC-04 |
| FR-IMP-01/02/03 | BR-10, BR-12, BR-13; SEC-40–43 | SafeFetcher, HtmlRecipeExtractor, ImportService, ImportJob, ImageStore; `/manage/import` | Core.Tests UrlRules; Importers.Tests HtmlImport (saved pages); Infra.Tests SafeFetcher, ImportService, ImageStore; Web.Tests ImportPage; E2E W3 | AC-10, AC-11, AC-12, AC-13 |
| FR-IMP-04/05 | BR-13; SEC-50–53 | RecipeMarkdown (Core), Text, Docx, Pdf extractors, UploadValidator | Core.Tests RecipeMarkdown, UploadRules; Importers.Tests FileImport; Infra.Tests UploadValidator; Web.Tests ImportPage; E2E W4 | AC-14, AC-15 |
| FR-IMP-06/07 | BR-04 | Review page (editor form), ImportRules duplicates | Core.Tests DuplicateRules; Infra.Tests ImportService; Web.Tests ImportPage; E2E W3/W4 | AC-16 |
| FR-ORG-01/02 | — | Tag, Collection tables; `/collections` | Web.Tests Tags, Collections | AC-20 |
| FR-SRCH-01/02 | BR-53; SEC-21 | RecipeSearch FTS5; `/search` | Infra.Tests Search; Web.Tests SearchInjection | AC-21, AC-22 |
| FR-VIEW-01/02 | BR-10 | Recipe page anatomy (7.3); cook mode `/recipes/{slug}/cook`, TimerRules | E2E W1, W6 cook mode; Core.Tests FR_VIEW_02_TimerRules; Web.Tests FR_EXP_01 | AC-23 |
| FR-EXP-01 | BR-10, BR-28 | Print layout and print.css; `/print` | E2E W6 one-page PDF; Web.Tests FR_EXP_01 | AC-24 |
| FR-EXP-02/03 | BR-10 | recipe-md v1 (9.7); RecipeExporter; `export.md`, `export.zip`, bulk zips | Core.Tests FR_EXP_02 writer; Infra.Tests FR_EXP_02; Web.Tests FR_EXP_01 | AC-25 |
| FR-SCL-01/02/03 | BR-20, BR-29 | ScaleRules, IngredientFactor, RecipeScaler; recipe toolbar | Core.Tests ScaleRules, IngredientFactor; Infra.Tests RecipeScaler; Web.Tests ScalingPage; E2E ScaleToolbar | AC-30, AC-31 |
| FR-MEAS-01/02 | BR-21–24, BR-28 | MeasureDisplay, DisplayPlanner, Unit, Food.Density, Food.Form | Core.Tests MeasureDisplay, DisplayPlanner, WeightFirst | AC-32, AC-33 |
| FR-MEAS-03 | BR-25 | Vague units | Core.Tests VagueQuantities | AC-34 |
| FR-MEAS-04 | BR-26 | YieldConversion | Core.Tests YieldConversion | AC-35 |
| FR-MEAS-06 | BR-27 | Count rounding | Core.Tests CountItems | AC-36 |
| FR-TOOL-01/02/03 | BR-30, BR-33 | KitchenTool, InventoryVersion, InventorySnapshot; `/manage/kitchen` | Core.Tests KitchenRules; Infra.Tests KitchenStore; Web.Tests KitchenPage; E2E W5 | AC-40 |
| FR-TOOL-04/05 | BR-31, BR-32 | SuggestionEngine, RecipeSuggestionState; `/manage/recipes/{id}/suggestions` | Core.Tests SuggestionEngine; Web.Tests SuggestionPage; E2E W5 | AC-41, AC-42 |
| FR-SHOP-01–04 | BR-40–42 | ShoppingRules, ShoppingService, shopping tables; `/shopping` | Core.Tests FR_SHOP_02; Infra.Tests FR_SHOP_01; Web.Tests FR_SHOP_01; E2E W6 | AC-50, AC-51 |
| FR-NUT-01/02 | BR-50, BR-51 | NutritionRules (Core), NutritionService, NutritionFacts, NutrientRef; recipe panel, `/manage/recipes/{id}/nutrition` | Core.Tests NutritionRules, NutritionText; Infra.Tests NutritionService; Web.Tests NutritionPage; E2E M6 | AC-55 |
| FR-ALG-01/02/03 | BR-52, BR-53 | AllergenRules (Core), RecipeAllergen, RecipeAllergenIndex; badges, "free of" filter | Core.Tests AllergenRules; Infra.Tests NutritionService; Web.Tests NutritionPage; E2E M6 | AC-56 |
| FR-HOME-01/02 | — | Home page; RecommendationRules (Core), RecommendationService, `Home:Hemisphere` | Core.Tests RecommendationRules; Infra.Tests RecommendationService; Web.Tests HomeRecommendation | AC-60 |
| FR-UI-01/02 | UX-03 | Theme script, UserPreference | E2E Theme | AC-61 |
| FR-AUTH-01/02/03 | SEC-01–14 | Policies; route access table (7.2) | Web.Tests AuthMatrix (every endpoint) | AC-70, AC-71, AC-72 |
| FR-AUTH-04 | SEC-04 | Identity TOTP | Web.Tests TwoFactor | AC-73 |
| FR-ADM-01 | SEC-72 | AuditEntry | Web.Tests Audit | AC-74 |
| NFR-05 | SEC-20–84 | Middleware, headers, CI checks | Web.Tests Headers, Csrf, Uploads, Ssrf; CI gates | AC-75, AC-76, AC-77 |
| FR-BKP-01–05 | BR-60–63; SEC-54 | BackupService, BackupRecord; `/admin/backups` | Infra.Tests Backup, Retention, Restore; E2E W7 | AC-80, AC-81, AC-82 |
| FR-INST-01–04 | SEC-60, SEC-70, SEC-71 | install.sh, unit file, `recipewarden admin create` | Installer container tests; Cli.Tests | AC-90, AC-91, AC-92, AC-93, AC-100 |
| NFR-01/03/06 | — | — | Perf test (5,000 recipes); Playwright accessibility scan (in-page checker, ADR 0045); coverage gate | AC-95, AC-96, AC-97 |
| FR-EXP-04 to 08 | BR-90–97; BR-10 | AiPromptBuilder, AiReplyReader, RecipeMarkdownValidator, AiVariantRules (Core); AiExchangeService; /export-ai, /manage/import/ai-response, /docs/recipe-md.schema.json | Core.Tests AiPromptBuilder, AiReplyReader; Infra.Tests AiExchangeService; Web.Tests AiExchangePage; E2E W10 | AC-26 to AC-29 |
| FR-BKP-06/07 | BR-62, BR-64–66; SEC-15, SEC-54 | install.sh --restore, /setup, CLI restore | Installer container tests (migration A to B); Web.Tests Setup; Cli.Tests Restore | AC-83, AC-84, AC-85 |
| FR-OPS-02–05 | BR-80–85 | HealthMonitor service, StorageSnapshot, HealthCheckResult; /admin/health, /health/ready | Core.Tests HealthRules, Projection; Infra.Tests StorageProbe; E2E W9 | AC-98, AC-99 |
| FR-SCL-04/05/06 | BR-110–114; BR-20, BR-21, BR-27 | ContainerRules; Recipe.Yield\*; KitchenTool (Container); recipe page; `/manage/recipes/{id}/cooked` | Core.Tests ContainerRules; Infra.Tests YieldAndPanStore; Web.Tests ContainerPage | AC-37, AC-38, AC-39 |
| FR-IMP-09/10 | BR-13, BR-93; SEC-44–47 | IAiRecipeParser, AI settings, AiCallLog; /admin/ai | Importers.Tests AiParser (stubbed provider); Web.Tests AiSettings, AiSsrfException | AC-17, AC-18 |
| FR-NUT-03 to 06 | BR-50, BR-54 | Unmatched report, mapping, NutrientRef (Custom), NutrientDatasetImporter, CLI `nutrition-import`; /manage/nutrition (/admin/nutrition-data in M7; FR-NUT-06 in M8) | Core.Tests NutritionRules; Infra.Tests NutritionService (dataset refresh); Cli.Tests NutritionImport; Web.Tests NutritionPage | AC-57, AC-58 |
| FR-NUT-07 | BR-116, BR-54 | FoodSuggestion, `FoodSuggestionService`, Python matcher (ADR 0051, 0052); `/manage/nutrition` | Core, Infra, Web, pytest | AC-101, AC-102, AC-103 |
| FR-IMP-11 | BR-118, BR-119 | `SecondOpinionRules`, `ImportService`, review page | Core, Infra (corpus), Web | AC-104 |
| FR-IMP-12 (M10) | BR-117 | Site reader in the URL import order, behind an Admin switch (ADR 0059) | M10 | AC-110 to AC-112, AC-131 |
| FR-IMP-13 | BR-128 to BR-131, BR-142 to BR-145; SEC-46, SEC-48, SEC-50, SEC-52 | AiProtocol image parts and labels, PhotoImportRules (Core), ImageEncoder.ForAi, ImportService.StartPhotosAsync, RecipeCardImage, `/manage/import` photo slots and recipe title, review photos and warnings, `/admin/ai` image test, recipe editor card photos | Core PhotoImportRules, PhotoPagesRules, CardPhotoRules; Importers AiProtocol; Infra PhotoImport, CardPhotoEdit; Web PhotoImport, CardPhotoPage | AC-126 to AC-130, AC-160 to AC-166 |
| FR-IMP-14 | BR-137; SEC-50, SEC-51, SEC-52, SEC-54 | RecipeZipRules, RecipeMarkdown image refs (Core), UploadValidator.CheckZip, RecipeZip, ZipImageService, ImportService and AiExchangeService zip reading; `/manage/import`, review and AI response pages | Core RecipeZipRules; Infra ZipImport; Web ZipImportPage | AC-145 to AC-149 |
| FR-OPS-06 | BR-119; SEC-90–95; NFR-10 | `PythonWorker`, health section, CLI `python-selftest`, `import-compare` | Infra, Web, Cli, pytest, smoke and installer tests | AC-103, AC-105 to AC-109 |
| FR-BKP-08 to 15 | BR-60–62; SEC-70, SEC-74, SEC-75 | Backup:AllowedFolders, apply-config, systemd drop-in, BackupSchedule, mount check (MountRules, ADR 0064), encryption (9.6.1) | Cli.Tests ApplyConfig; Infra.Tests BackupDestination, Retention, Encryption; installer container tests | AC-86, AC-87, AC-88, AC-89 |

## 11. Acceptance criteria

Each criterion is written Given / When / Then and becomes at least one automated test. A requirement is done when all its criteria pass in CI.

### 11.1 Recipes and import

| ID | Criterion |
| --- | --- |
| AC-01 | Given an Editor, when they save a recipe with a title, one ingredient and one step, then it is published, has a unique slug, and appears in search within 1 s. |
| AC-02 | Given a recipe missing steps, when saved, then it saves as Draft and the editor shows "Add at least one step to publish". |
| AC-03 | Given the line "1 ½ cups all-purpose flour, sifted", when parsed, then quantity 1.5, unit cup, food all-purpose flour, preparation "sifted", confidence at least 0.8, and the raw text is kept. The parser passes at least 95% of a 500-line real-world corpus. |
| AC-04 | Given a deleted recipe, then it is hidden from readers, listed in trash, restorable for 30 days, and purged after. |
| AC-10 | Given a URL whose page has schema.org Recipe JSON-LD, when imported, then title, ingredients, steps, times, yield and image URL are extracted and shown for review. |
| AC-11 | Given "copy image" is unticked, when the import is saved, then no image is downloaded. Ticked: the image is downloaded, re-encoded, and its source URL stored. |
| AC-12 | Given any Web-sourced recipe, then reading view, print and Markdown export all show the source name and a working link to the original URL. |
| AC-13 | Given URLs resolving to 127.0.0.1, 10.0.0.5, 192.168.1.10, 169.254.169.254, \[::1\], or a public URL redirecting to one of them, when imported, then the request is refused and logged, and no connection is made to that address. |
| AC-14 | Given a recipe exported as recipe-md v1, when re-imported, then all fields are identical (round-trip test over the fixture set). |
| AC-15 | Given a .docx and a text PDF with "Ingredients" and "Directions" headings, when imported, then ingredients and steps are separated correctly. A .docm, an encrypted PDF or a 60 MB file is rejected with a clear message. |
| AC-16 | Given an import whose source URL already exists, then the review page shows "Possible duplicate" with a link and requires a choice before saving. |
| AC-117 | Given a Markdown file with five custard variations, then five drafts are made, each with servings, prep and cook times, headed steps from its `###` headings, its nutrition panel, and no table of contents, dividers or Markdown marks. |
| AC-118 | Given a file with a recipe's single and double batch, then one draft "Kansas Corn Bake" is made with servings 6–8, pan 8x12 and five headed steps; its notes hold the double batch's pan, times, steps and doneness notes; the review offers "Import it as its own recipe", which makes the second draft. |
| AC-119 | Given a recipe whose steps are headed by bold lines and whose ingredients hold two versions of a sauce, then five headed steps are made, indented bullets stay in step 5, italics are removed, and the review warns about the two sauces. |
| AC-137 | Given the street corn import with "Sauce (Side Dish)" and "Sauce (Taco Topping)", when the reviewer keeps Side Dish and chooses split, then two drafts "… (Side Dish)" and "… (Taco Topping)" are in the batch, each with the corn group and one sauce and no warning; keep-only leaves no Taco Topping lines; move-to-notes lists them in the notes. |
| AC-138 | Given the wing sauce file (one title, an oil and a butter version, a 16 oz batch in the oil version), then two drafts "… (Homemade, Oil Based Sauce)" with 10 ingredients, 6 steps, Makes "about 1 1/2 cups", prep 5 / cook 5 / total 10 min and the 16 oz batch folded into its notes, and "… (Homemade, Butter Based Sauce)" with 8 ingredients, 5 steps, Makes "about 3/4 cup", prep 3 / cook 7 min; both have the shared description and the "Choosing the Right Sauce" notes; a stated yield is saved as Entered. |
| AC-139 | Given a cake whose "For the cake" and "For the frosting" sections each have ingredients and steps but no facts of their own, or a file with one version heading, then one draft is made. |
| AC-140 | Given "Yield: approximately 2 cups of dressing" (or "Approximately 1 1/2 cups of sauce" under a Yield heading), then Makes is "about 2 cups" ("about 1 1/2 cups"). |
| AC-141 | Given an import with 1 cup hot sauce and 1/3 cup oil and no yield, then the review prefills Makes "about 1 1/3 cups" with a warning; saved unchanged the yield is Estimated; changed to 12 fl oz it is Entered. |
| AC-142 | Given an import of 3 lb chicken wings, 2 eggs and 1/2 cup hot sauce with no yield, then Makes stays empty. |
| AC-143 | Given an AI reply with two recipe-md documents (two versions, each with `yield:`), then two drafts are made with their yields; "Re-parse with AI" on the second draft of a two-version batch keeps the second version. |
| AC-144 | Given any import review, then the editor form is a card, Save draft, Publish and Discard this import are in its sticky bar inside the card edges (also when AI-parsed), Discard posts with an antiforgery token, and the Import options box shows only when it has an option. |
| AC-145 | Given a single-recipe export .zip, when it is imported, then the review page has every field the .md holds, its finish image and its step images on the right steps, and after Save the recipe has them (round trip with FR-EXP-02). |
| AC-146 | Given a bulk export .zip of three recipes, when it is imported, then there are three review jobs in one batch, each with its own images. |
| AC-147 | Given a zip whose .md names an image that is missing or not an image, when it is imported, then the recipe imports with a warning naming the path, and unticking "Save the images" saves it without images. |
| AC-148 | Given a zip with a `../` or absolute entry, an encrypted entry, more than 2,000 entries, more than 200 MB unpacked or more than 25 recipes, when it is imported, then it is refused with a clear message and no job or file is written. |
| AC-149 | Given Import AI response and a recipe .zip, when a block is saved as a variant with "Save the images" ticked, then the variant has the zip's finish and step images. |
| AC-150 | Given steps `## Pepper Steak`, five steps, `##Rice`, five steps (or the same with `Pepper Steak:` and `Rice:`), when saved, then the recipe shows two sections of five steps each numbered from 1, and no step reads "Pepper Steak" or "Rice". |
| AC-151 | Given `## Crust`, `1. **Make the dough:**` with text below, `2. …`, `## Filling`, `3. …`, when saved and opened in the editor, then the step headings are kept and the box shows each section numbered from 1 with `## Name` lines. |
| AC-152 | Given `1. **Brown the meat**` with text on the next line, then one step whose text starts with bold "Brown the meat" and has no heading; `**Sear.** Brown the meat` is bold text too; `**Rinse:**` gives the heading "Rinse". |
| AC-153 | Given a step `Stir **gently**, *never* ++whisk++ <b>…</b>`, then the recipe page, print and cook mode show strong, em and u, the `<b>` as text, and no asterisks; JSON-LD has the plain text. |
| AC-154 | In the steps toolbar, B with words selected wraps them in `**`; with nothing selected it inserts `****` with the cursor inside; a second click removes it; Section on a line adds `## `; Step heading turns the line into `**…:**`. |
| AC-155 | Given steps in the editor, when the Preview tab is chosen, then the steps are shown with their sections, numbering, headings and emphasis, without saving. |
| AC-156 | Given ingredients `## For the crust` and `For the filling:`, when saved and opened in the editor, then the recipe has the two groups and the box shows both as `## Name`. |
| AC-157 | Given saved steps "Pepper Steak", five steps, "Rice", five steps, when the review runs after the upgrade, then the recipe is listed once with both names, the recipe is unchanged, and "Preheat the oven to 350°F." or "Rinse rice" would not be listed. |
| AC-158 | Given the review has run, when the app starts again, then nothing is listed again; given a fresh install, its first start records the review without listing anything. |
| AC-159 | Only Admins see the notice and `/admin/step-review`; Done and saving the recipe take it off the list; Clear all empties it; the posts need the antiforgery token. |
| AC-160 | The photo form shows four slots, "Photo 1 (front)" (required), "Photo 2 (back)", "Photo 3" and "Photo 4", each taking one file without `capture`; photos posted from the slots are sent in slot order and an empty slot is skipped. |
| AC-161 | With two or more photos, the request to either provider has a "Photo N of M" text part before each image, in order; one photo has no label. |
| AC-162 | The instructions tell the model to ignore other recipes' text and yields and to put handwriting in Notes as "Handwritten:" lines; a typed recipe title is sent, also on "Re-parse with AI", and the source name never is; a title on two lines or over 200 characters is refused with a message and nothing is sent. |
| AC-163 | Given two invented cookbook pages and a reply with "Handwritten:" note lines, review keeps the printed amounts in the ingredients and lists each handwritten line with the handwriting warning, also after "Re-parse with AI". |
| AC-164 | An Editor can add card photos to any recipe, up to 4 (a fifth is refused with a message), and they show on the recipe page in the order added; the form's version does not change. |
| AC-165 | Move up/down changes the order on the recipe page and in the Markdown zip export; Remove takes the photo off the recipe, positions stay without gaps, and the image is purged once nothing references it. |
| AC-166 | Anonymous readers see the card photos but no controls; the add, move and remove handlers refuse them, and refuse a post without the antiforgery token. |
| AC-120 | Given two recipes titled "Chocolate Custard" and "Vanilla Custard" with overlapping ingredients at double amounts, then both are imported as separate drafts. |
| AC-17 | Given the AI parser is disabled, then no request is made to any AI host during any import (asserted by test). Given it is enabled with the Claude provider, when a blog-prose fixture with no structure is imported, then a draft with ingredients and steps reaches the review screen with AI-parsed fields marked, and nothing is saved until the user confirms. |
| AC-18 | Given an OpenAI-compatible endpoint at 192.168.1.50:11434 is configured, then calls to it succeed while any other private address is still refused; the saved API key never appears in the UI, logs or audit; when the monthly cap is reached, AI parsing pauses with a message and the rules-based parser is used; a model reply containing HTML or script is stored as inert text. |
| AC-126 | Given the AI parser is off, or on with a model not marked image-capable, then /manage/import shows no photo form, a posted photo import is refused with the reason, and no request is made to any AI host (asserted by test). |
| AC-127 | Given a 4032×3024 JPEG with EXIF GPS and description tags and a rotate-90 orientation, when it is sent for photo import, then the image in the request is an upright JPEG with a long edge of at most 1568 px and no EXIF or other metadata (asserted on the captured request). |
| AC-128 | Given the Claude provider and an invented two-sided card, when imported, then the request holds both images in order with the recipe-md instructions, and a draft reaches review with its fields marked AI-parsed, the photos shown and `[unclear]` lines warned; nothing is saved until the Editor confirms. With the OpenAI-compatible provider the request sends `image_url` data parts. |
| AC-129 | Given a photo import saved with "Save the card photo" ticked, then the recipe has its card images in order, served through /media under the recipe's rule and included in the Markdown zip export; unticked, no card image is kept. Given `[unclear]` left in an ingredient amount, then saving is refused with the line named. |
| AC-130 | Given five photos, a HEIC file, an 11 MB JPEG, or photos whose request would exceed 4 MB, then the import is refused with a clear message and no connection is made; given the monthly cap is reached, then photo import shows the cap message and sends nothing. |

### 11.2 Organization, viewing and output

| ID | Criterion |
| --- | --- |
| AC-20 | Given tags "Dinner" and "dinner", then only one tag exists. Collections can be created, reordered and are visible to anonymous readers. |
| AC-21 | Given a search for "chicken lime", then recipes containing both terms in any indexed field rank above those containing one. |
| AC-22 | Given search input with FTS operators or quotes (e.g. `" OR 1=1 --`, `NEAR(`), then the search returns safely with no error and no SQL/FTS syntax is executed. |
| AC-23 | Given an anonymous reader on a phone, then the recipe page has no edit controls, cook mode keeps the screen awake where supported, and steps can be checked off. |
| AC-24 | Given a recipe at 2x with weights shown, when printed, then the printout shows the 2x amounts, weights, source credit and URL, no navigation, and a 15-ingredient, 10-step recipe fits on one Letter page. |
| AC-25 | Given a recipe, when exported, then the .md file validates against recipe-md v1; with images chosen, a .zip contains the .md and images with relative links. |
| AC-26 | Given a Web-sourced recipe, when exported for AI with goal "healthier" and "include My Kitchen" ticked, then one .md file (or clipboard text) contains the instruction header, the goal, the active tool list, and the recipe in valid recipe-md v1 with source credit, and contains no user names, emails, settings or IPs. |
| AC-27 | Given an AI reply containing a modified recipe-md block surrounded by chat text, when pasted into Import AI response, then the block is extracted, a diff against the parent is shown, and saving creates a variant linked to the parent with the original attribution plus "Adapted with AI assistance". A reply with no valid block shows which required sections are missing and saves nothing. |
| AC-28 | Given a recipe with garlic, when the user selects "Reduce a flavour" → garlic → a little and "Increase a component" → filling → double, then the preview contains one instruction per goal naming garlic and the filling, the last-time note and constraints as entered, and the reply contract (recipe-md v1 + "## Changes"). Editing the preview and copying yields exactly the edited text. |
| AC-29 | Given "Reduce garlic" and "Increase garlic" both selected, then generation is blocked with a conflict message until resolved. Given no goals selected, then the general review prompt is produced. Given an AI reply with a "## Changes" section, then the review page shows it and the saved variant's notes contain it. |

### 11.3 Scaling and measurement

| ID | Criterion |
| --- | --- |
| AC-30 | Given a 4-serving recipe, when 1.5x, 2x, or custom 10x is chosen, then every scalable amount is multiplied and servings show 6, 8, 40. The stored recipe is unchanged. |
| AC-31 | Given "I have 3 lb chicken" on a recipe calling for 1.5 lb, then the factor 2x is applied. |
| AC-32 | Given a standard US spoon/cup set and no scale, when 3/4 cup is scaled 1.5x, then it shows "1 cup + 2 Tbsp" (exact 1 1/8 cups). |
| AC-33 | Given a scale (1 g resolution) in inventory and a baking recipe calling for 2 cups flour, then flour shows "250 g" with "2 cups" as secondary; with no density for an ingredient, its original volume is kept. |
| AC-135 | Given an Adjust-A-Cup marked "1/8 to 1 cup by 1/8" and the standard set, when a recipe needs 5/8 cup stock, then it shows "⅝ cup" (one fill) rather than "½ cup + 2 Tbsp"; markings that do not read are refused with an example. |
| AC-136 | Given the only ½ Tbsp, when it is retired, then the page asks first and names ½ Tbsp as lost; Retire anyway retires it. Given a ¼ cup also marked on a jug, when the ¼ cup is retired, then it retires at once and says ¼ cup is still covered by the jug. |
| AC-34 | Given "a pinch of salt" scaled 10x, then it shows "about 5/8 tsp (\~10 pinches)" using the nearest available spoons; "salt to taste" never changes. |
| AC-35 | Given "4 cups cooked shredded chicken", then a note shows the raw boneless estimate as a range with its basis, and the shopping list uses the raw amount. |
| AC-36 | Given 3 eggs scaled 1.5x, then the display is "4 eggs + 1 yolk" or "4 1/2 eggs (4 eggs + 2 Tbsp beaten)" per the rule, never "4.5 eggs". |
| AC-37 | Given a sauce with a measured yield of 12 fl oz and a 16 oz squeeze bottle at 90% fill in My Kitchen, when Fit to container is chosen, then the factor is 1.2, every ingredient is scaled 1.2x, and the result reads "fills about 14.4 of 16 fl oz". Choosing 3 bottles gives 3.6x. |
| AC-38 | Given the same sauce at 2x, when "How many containers?" is chosen for the 16 oz bottle, then it shows "1 full bottle + about 2/3 of another" (24 ÷ 14.4). |
| AC-39 | Given a recipe with no stored yield, when Fit to container is chosen, then the user can enter a yield or accept an estimate labelled as such, with unconvertible ingredients listed; after marking it cooked and entering the measured yield, later container scaling uses the measured value. |

### 11.4 Kitchen inventory and suggestions

| ID | Criterion |
| --- | --- |
| AC-40 | Given an Editor adds a 1/8 tsp spoon, then the inventory version increments, and recipes viewed afterwards use it in display plans. |
| AC-41 | Given a recipe last evaluated at version 3 and current version 4 (scale added), when it is opened, then a banner offers weight measurements; after dismiss, it does not show again at version 4. |
| AC-42 | Given an inventory change that does not affect a recipe's display plan, then no banner shows on that recipe. |
| AC-113 | Given the kitchen form, then only the chosen type's fields are shown (no units or fill % for a spoon); posting a fill % or scale units with a spoon stores neither. |
| AC-114 | Given a scale labelled "Max 14000g x 1g", when "1" is entered as its resolution, then it is saved as 1 g; "60 g" is refused with a reason. |
| AC-115 | Given a 1 g scale just added and a recipe offering flour and milk by weight, when an Editor unticks flour and saves, then milk shows in grams, flour stays "2 cups", no banner returns, and the editor shows "By weight" for milk and "As written" for flour. A weight under 5 g shows the small-amount hint. |
| AC-116 | Given the same banner, when a reader ticks only milk and presses Show me, then only milk is weighed in that view and nothing is saved. |

### 11.5 Shopping, nutrition, allergens, home and theme

| ID | Criterion |
| --- | --- |
| AC-50 | Given two recipes needing 1 cup and 4 Tbsp butter, when added to a list, then one line shows 1 1/4 cups (2 1/2 sticks) with both recipes as sources. |
| AC-51 | (revised, ADR 0057) Given a roux recipe needing butter and all-purpose flour, both staples, when added to a list, then both appear under "Check before you buy" with their amounts and the recipe, and neither is on the main list. When Need it is pressed for butter, butter moves to its store section and flour stays to check. Answers persist across devices. |
| AC-52 | Given flour is answered Have it, when the list is opened on another device, then flour shows "You have it" and is not counted in "staples to check"; an unanswered staple does not stop the list finishing. |
| AC-53 | Given staples eggs (Fridge, usual amount 1 dozen) and foil (household item, Under the sink) that no recipe needs, when Check staples is opened, then they appear after recipe staples, grouped by location in kitchen order; ticking eggs adds "egg 12" to Dairy and Eggs marked Restock. |
| AC-54 | Given butter is both needed by a recipe and restocked, then one butter item shows both sources. |
| AC-125 | Given an anonymous visitor, then /manage/staples and /shopping/{id}/staples redirect to sign-in; Have it / Need it needs a valid antiforgery token and only answers staples on that list; staple changes are audited. |
| AC-133 | Given staples under "Under the sink" and "Freezer", when an Editor renames "Under the sink" to "Sink cupboard", moves it first, removes "Freezer" and adds "Garage", then the walk-through and the staples page list Sink cupboard first, its staples with it, the freezer's staples under Other, and Garage can be chosen. A duplicate name is refused. |
| AC-55 | Given imported nutrition, then it displays labelled "from source"; given none, calculated values show with completeness %, and below 70% are labelled partial. |
| AC-56 | Given "2 Tbsp soy sauce", then Soy and Wheat badges appear; an Editor override to remove Wheat (gluten-free tamari) persists after re-detection. |
| AC-132 | Given an ingredient line whose allergen check times out, then the recipe may contain every allergen (no line is treated as allergen-free), and lines that were checked keep "Contains". |
| AC-60 | Given 20+ recipes, then home shows a search box, up to 8 recommended, 8 recently added, collections and tag links, with no empty sections rendered. |
| AC-61 | Given an anonymous visitor picks dark mode, when they return a week later, then the site loads in dark mode with no light flash. |
| AC-134 | Given any page, then it links /favicon.ico, /favicon.svg, /apple-touch-icon.png and /manifest.webmanifest, all served anonymously; the manifest is named from the site name and lists icons that load; Chrome reports no installability error other than being in a private window. |
| AC-57 | Given 3 recipes use "gochujang" with no match, then it tops the unmatched report with count 3; after an Editor maps it, all 3 recipes recalculate and their completeness rises. Given a custom food entered from a label (serving 30 g, 110 kcal), then 100 g is stored as about 367 kcal. |
| AC-58 | Given a newer USDA dataset file is uploaded, then existing mappings are kept by USDA id, foods missing from the new set are flagged, the dataset version updates, and no network request is made at any point. |

### 11.6 Security and administration

| ID | Criterion |
| --- | --- |
| AC-70 | Given an anonymous request to any route not marked Anonymous in 7.2, then the response is a redirect to sign-in (pages) or 401 (htmx/API). The test enumerates every registered endpoint. |
| AC-71 | Given an Editor, when calling any `/admin/*` endpoint, then 403. |
| AC-72 | Given an Editor posting a form with an added `Role=Admin` or `Id` field, then the extra fields are ignored and nothing escalates. The last Admin cannot be demoted. |
| AC-73 | Given 2FA enabled, then sign-in requires a valid TOTP or recovery code. |
| AC-74 | Given any create, update, delete, import, restore or role change, then an audit entry records user, action, entity, time and IP. |
| AC-75 | Given a POST without a valid antiforgery token, then 400 and no change. |
| AC-76 | Given a recipe description containing `<script>` or an `onerror` attribute, then the page renders it as inert text; CSP and security headers are present on every response. |
| AC-77 | Given 6 wrong passwords, then the account is locked for 15 minutes and the message does not reveal whether the user exists. |

### 11.7 Backup, install and quality

| ID | Criterion |
| --- | --- |
| AC-80 | Given "Back up now", then an archive with database, media, config and a valid manifest is created and listed with its size and checksum. |
| AC-81 | Given a daily schedule with retention keep-7-daily, 4-weekly, 6-monthly, after 60 simulated days, then exactly those archives remain and the newest is never deleted. |
| AC-82 | Given a valid archive, when restored, then a pre-restore backup is made, data matches the archive, and the site returns to service. A tampered archive (checksum mismatch or `../` path) is rejected before anything changes. |
| AC-90 | Given a clean Debian 12/13 or Ubuntu 24.04/26.04 host, when `install.sh --port 5080` runs, then dependencies are installed as needed, the service is enabled, starts on reboot, and `/health` returns ok on the chosen bind address and port. |
| AC-91 | Given port 5080 in use, then the installer stops before changing anything and suggests a free port. |
| AC-92 | Given an installed v1.0, when a v1.1 install runs with `--upgrade` and the new build fails health, then it rolls back to v1.0 automatically. |
| AC-93 | Given `install.sh --bind 192.168.1.15 --port 5080 --trusted-proxy 192.168.1.20`, then the service listens on 192.168.1.15:5080; a request from 192.168.1.20 (the tunnel container) succeeds and its `CF-Connecting-IP` is used as the client IP; a request from any other LAN address is refused; forwarded headers from an untrusted address are ignored. `install.sh --reconfigure --bind 192.168.1.16` moves the listener and firewall rule without data loss. |
| AC-95 | Given 5,000 seeded recipes, then p95 page render is under 300 ms and search under 200 ms on a 2-vCPU host. |
| AC-96 | Given the axe accessibility scan on home, recipe, editor and admin pages in both themes, then zero serious or critical violations. |
| AC-97 | Given any build, then all tests run and pass, coverage thresholds hold, and no high/critical vulnerable package or secret is found, or the build fails. |
| AC-83 | Given a backup from host A and a clean host B, when install.sh --restore backup.tar.gz --bind 192.168.1.30 runs on B, then B starts with all recipes, images, users and inventory from A, listens on 192.168.1.30, and none of A's network settings are applied. |
| AC-84 | Given a fresh install without --restore, then /setup requires the setup token, offers Start new or Restore from backup, and after either completes returns 404 permanently. A request to /setup without the token is refused. |
| AC-85 | Given the service is running, when recipewarden restore \<archive> runs in the shell, then it takes a pre-restore backup, stops the service, restores, migrates, restarts, and the health check passes. An archive from a newer version is refused before any change (BR-65). |
| AC-98 | Given an Admin opens Health, then database size, WAL size, reclaimable pages, last integrity check, volume total/used/free, space by category and last backup age are shown, and the byte figures match the filesystem within 1%. |
| AC-99 | Given simulated free space at 15%, then status is Warning, Admins see a banner with a recommendation, and /health/ready returns 200; at 8% status is Critical and /health/ready returns 503. Given 30 days of snapshots growing 100 MB/day with 3 GB free, then the projection shows about 30 days until full. |
| AC-100 | Given `recipewarden admin create` or the installer's `--admin-email` with an invalid email (e.g. `name@#example.com`, `name@example`, `na..me@example.com`), then it stops with a message quoting the address and the reason before asking for a password or writing anything. Given an email that already has an account (any letter case), then the CLI stops with "already exists" before asking for a password. Valid emails are plain ASCII: letters, digits and . _ + - before the @ (no leading, trailing or double dot, at most 64 characters), dot-separated labels of letters, digits and hyphens after it ending in a letters-only top-level domain, at most 254 characters in all. |
| AC-86 | (PennyWarden AC-BKP-001 to 004) A relative path, or one under /home, /root or /run/user, makes apply-config fail with nothing changed; a missing folder is a warning and the service still starts; the drop-in has exactly one ReadWritePaths="-\<folder>" per listed folder and is removed for an empty list; if health fails after apply-config, the previous drop-in is restored. |
| AC-87 | (AC-BKP-005, 006) Saving a schedule whose destination is not in the allowed list is refused and the saved value is always the config entry; Test on a writable listed folder succeeds and leaves no probe file; on a read-only folder it reports the OS error with the hint. |
| AC-88 | (AC-BKP-007 to 009) An interrupted backup leaves no file with the final name; retention never deletes a file it did not write; with the share unmounted (its folder on the server's own disk, #51), the run fails and nothing is written. |
| AC-89 | (AC-BKP-010) A failed run shows the Admin banner and is retried after 1 hour, then 2, then 4; the next scheduled run still occurs on time; a run missed while the service was stopped runs at the next start. A backup archive cannot be read without the recovery kit and passphrase, and a restore with the wrong passphrase changes nothing. |

### 11.8 Python adapters (M9, M10)

| ID | Criterion |
| --- | --- |
| AC-101 | (M9) Given the unmatched ingredient "brown sugar" and a working worker, when an Editor asks for suggestions, then "Sugars, brown" (or the FNDDS/Foundation equivalent present locally) is shown with its confidence, and confirming maps every recipe using it and recalculates nutrition. |
| AC-102 | (M9) Given a suggestion whose FDC id is not in the local dataset (or is removed), then it is not shown. |
| AC-103 | (M9) Given the worker is unavailable or turned off, then the unmatched report and import work as in v1, the health page shows the worker state, and no error page is shown. |
| AC-104 | (M9) Given an imported line the parsers read differently (e.g. "1-1/2 cups milk"), then the review page marks that line with the second reading; saving keeps the editor's text unchanged. |
| AC-105 | (M9) Given the worker returns malformed, oversized or late output, then the request completes with the .NET result, the process is gone, and one warning is logged. |
| AC-106 | (M9) Given the network is unavailable to the worker, then `python-selftest` passes from the built package (models bundled), and an attempted connection fails inside the worker. |
| AC-107 | (M9) Given each installer matrix image, when the package is installed, upgraded and rolled back, then `recipewarden python-selftest` passes after each step. |
| AC-108 | (M9) Given a Python dependency with a disallowed licence or a known vulnerability, then CI fails. |
| AC-109 | (M9) `recipewarden import-compare` reports, for each saved URL import, the .NET method, whether a site scraper exists and how the two readings differ; it reads only `<data>/imports` and writes nothing. With `--url <address>` (repeatable; owner, 2026-11-25) it fetches each page once through SafeFetcher (SEC-40 to SEC-42) and compares it the same way, saving nothing; a page it cannot fetch is reported with the reason and the paste route. |
| AC-110 | (M10) Given a supported host whose page has no complete JSON-LD/microdata recipe, then the import uses the site scraper, shows "Site reader" as the method, and credits the source as usual. |
| AC-111 | (M10) Given a page whose JSON-LD result is complete, then the .NET result is used even if a site scraper exists. |
| AC-112 | (M10) The site scraper only ever receives HTML from SafeFetcher or paste; a test proves no fetch is attempted. |
| AC-131 | (M10, ADR 0059) Given site readers are off (the default), then no URL or paste import calls the site reader and imports read as before; given they are on and the worker fails, then the import uses the .NET reading. |

## 12. Project instructions and kickoff prompt

Use the block below as the custom instructions for a Claude Project, and save the same text as `CLAUDE.md` at the repo root so Claude Code follows it when it builds and runs tests in the repo. Upload this spec (exported as Markdown) to the project knowledge and keep it at `docs/spec.md`.

### 12.1 Project instructions (paste as-is)

```markdown
# RecipeWarden — working agreement

You are the lead developer on RecipeWarden, a private, self-hosted recipe app.
The specification in docs/spec.md is the source of truth. Requirement IDs (FR-, NFR-),
rules (BR-, SEC-, UX-) and acceptance criteria (AC-) are referenced in code, tests and commits.

## Stack (do not change without an ADR in docs/adr/)
- .NET 10, C#, ASP.NET Core Razor Pages + htmx, EF Core 10 + SQLite (WAL, FTS5)
- ASP.NET Core Identity; Serilog; SkiaSharp; AngleSharp; Markdig; OpenXml; PdfPig; Cronos
- Tests: xUnit v3, Shouldly, NSubstitute, Verify, WebApplicationFactory, Playwright
- Target: Linux x64 headless, self-contained build, systemd service `recipewarden` behind Cloudflare Tunnel;
  bind IP/port set at install (loopback, or the host's LAN IP when cloudflared runs in a separate container)
- Optional AI parser (off by default): Claude API or an OpenAI-compatible endpoint, via plain HttpClient
- Python adapters (ADR 0051): bundled CPython 3.13 runs `rw_worker` (python/, uv-locked) as a short-lived, offline
  process behind Core interfaces; .NET stays the parser of record and every Python feature falls back to it

## How we work
1. Before coding, restate the requirement IDs in scope and list the acceptance criteria you will satisfy.
2. Write or update tests first. Every AC gets at least one automated test tagged [Trait("Req", "<ID>")].
3. Implement the smallest change that passes. Keep Core free of I/O.
4. Run the full test suite. Never skip, weaken or delete a test to make it pass; if a test is wrong,
   explain why and get agreement first.
5. Update docs/traceability.md and, if behaviour changed, docs/spec.md (with a changelog line).
6. Deliver complete files with paths, not fragments. Summarize what changed, tests added, and any risks.

## Non-negotiables
- Every SEC rule in section 5 applies to every change. Anonymous access only where section 7.2 says so.
- No raw SQL string building; no Html.Raw on user or imported content; antiforgery on all unsafe methods.
- All outbound HTTP goes through SafeFetcher (AI endpoints included). All uploads go through UploadValidator.
- Backups write only to folders in Backup:AllowedFolders, applied with `recipewarden apply-config`;
  a destination is never taken from request text.
- AI parser output is untrusted input: schema-validated, sanitized, reviewed by a person; never executed or rendered as HTML.
- Nutrition data is local only; no online lookups.
- Business rules live in Core with unit tests, not in Razor pages.
- No new package without stating its licence; permissive licences only.
- Warnings are errors. Nullable is on. No TODOs left without an issue reference.
- Public GitHub repo: keep CI under ~8 minutes; use the CI gates in 9.9; no self-hosted runners.
- Server commands use curl, tar and sha256sum only; never the GitHub CLI (section 9.5).

## When unsure
If the spec is silent or contradictory, stop and ask, proposing 2-3 options with a recommendation.
Record decisions as short ADRs in docs/adr/NNNN-title.md.

## Commit and PR style
Conventional commits referencing IDs, e.g. "feat(scaling): FR-SCL-01 custom factor (AC-30)".
One milestone (section 9.10) per branch; PR description lists IDs, ACs, and test evidence.
```

### 12.2 Kickoff prompt (first session)

```text
We are starting milestone M0 (Foundations) from docs/spec.md, section 9.10.

1. Read the decisions table (section 2). If anything in it conflicts with what you are about
   to scaffold, stop and raise it before writing code.
2. Propose the solution layout from 9.2, Directory.Build.props (nullable, warnings as errors,
   analyzers), and Directory.Packages.props with pinned versions and licences.
3. Create: Web project with the global layout, light/dark/system theme (FR-UI-01, UX-03),
   /health, security headers and CSP (SEC-23, SEC-62), Identity with Admin/Editor roles and
   the fallback policy (SEC-10, SEC-11), and the endpoint auth-matrix test (AC-70).
4. Create the CLI with `admin create`, `health` and an `apply-config` skeleton (FR-BKP-09, AC-86).
5. Create ci.yml per 9.9 and dependabot.yml; add gitleaks.
6. Create deploy/install.sh skeleton with argument parsing, OS check and port check (AC-91),
   plus a container test for it.
7. Stop and show me the test results and a short list of anything you had to assume.
```

### 12.3 Prompts for later milestones

Reuse this shape per milestone: "Start M<n> from section 9.10. In scope: <IDs>. Show me the test list for these ACs before writing implementation code."

## Changelog

- v0.38 (2026-12-19): Editing recipe-card photos after saving (#79). FR-IMP-13 — the editor can add to, reorder and remove card photos. BR-145; 7.2 edit handlers; 8.2 RecipeCardImage note; AC-164 to AC-166.
- v0.37 (2026-12-19): Photo import across pages or sides (ADR 0067, #78). FR-IMP-13 and W11 — numbered photo slots and an optional recipe title. BR-142 — slots in order with "Photo N of M" labels. BR-143 — other recipes in the frame ignored; the title hint. BR-144 — handwriting kept in Notes as "Handwritten:" lines, with a review warning. SEC-46 — the typed recipe title may be sent; file names and the source name never are. AC-160 to AC-163.
- v0.36 (2026-12-18): Step sections, headings and emphasis (ADR 0065, #72). BR-138 — `## Name` sections numbered from 1 and `**Heading:**` step headings, in the editor and every import; bold without the colon is bold text. BR-139 — bold, italic and underline kept in step text and shown as strong, em and u (SEC-22 amended). BR-140 — `## Name` ingredient groups. BR-127 — the bold line before a numbered item needs its colon. 9.7 example shows a step heading and emphasis. AC-150 to AC-156. One-time step review after the upgrade (ADR 0066, #73): BR-141, 7.2 `/admin/step-review`, AppSetting keys `Review.StepSections.Done` and `.Flags`, AC-157 to AC-159.
- v0.35 (2026-12-13): BR-10 — the source link opens in a new tab on the recipe and print pages (#58).
- v0.34 (2026-12-13): Backup mount check (ADR 0064, #51). FR-BKP-12 — the kernel's mount table replaces the marker file; `Backup:LocalFolders` for folders deliberately on the server's disk (owner, after comparing with PennyWarden). FR-BKP-09 — apply-config lists each folder's mount and warns when one is not mounted. FR-OPS-02 — Health shows the mount source or "not mounted". AC-88 — "with the share unmounted". 9.6 setup drops the marker step.
- v0.33 (2026-12-13): Recipe .zip import (ADR 0063, #53). FR-IMP-14 — import an export .zip with its images on the Import page and Import AI response, at most 25 recipes per zip (owner). BR-137 — image references resolved inside the zip only; warnings, never failures; step images follow their step text. SEC-50 adds .zip; SEC-51 zip caps. 7.2 `?handler=ZipImage` on the review and AI response pages; 8.5 ImportJob SourceKind Zip and the batch folder's `zip-<n>.webp`; 9.7 image lines are read on import. AC-145 to AC-149.
- v0.32 (2026-11-25): Owner testing (ADR 0062). FR-IMP-04 — several versions of one recipe under one title. BR-133 — versions become drafts, a batch section inside one is folded; BR-134 — loose yield words and facts under Yield and time headings; BR-135 — an unstated Makes is prefilled with the ingredient estimate and saved as Estimated; BR-136 — the AI parser asks for the stated yield and one document per version, and re-parse keeps the matching version. AC-138 to AC-144 (AC-144: the review page's action bar).
- v0.31 amendment (2026-11-25): AC-109 widened: `import-compare --url` compares a given page (owner: to try sites whose imports failed).
- v0.31 (2026-11-25): BR-56 — markings on cups, spoons and jugs, used by the display planner (ADR 0018 amendment 1); AC-135. BR-57 — one measure of each size is enough; retiring the only measure of a size asks first (ADR 0018 amendment 1); AC-136. BR-132 — two versions of an ingredient group: keep one and drop, move to notes, or split (ADR 0056 amendment 1, D3 accepted); AC-137.
- v0.30 (2026-11-25): BR-55 — an allergen check that cannot finish never reports a line as allergen-free (ADR 0036 amendment 1); AC-132. BR-49 — editable kitchen locations for staples (ADR 0057 amendment 1); AC-133. UX-15 — favicon, app icons and an installable web app manifest (ADR 0060); AC-134; 7.2 manifest and icon routes.
- v0.29 (2026-11-24): M10 site readers (ADR 0059): FR-IMP-12 and BR-117 revised (Admin switch `Import.SiteReaders`, off by default, replaces the config value); AC-131; 7.2 /admin/health; 9.10 M10.
- v0.28 (2026-11-24): Photo import through the AI parser (ADR 0058, milestone M8b before M9). D-13; FR-IMP-13; BR-128 to BR-131; SEC-48; SEC-50 and SEC-52 clarified; W11; AC-126 to AC-130; 7.2 import and /admin/ai; 8.2 RecipeCardImage; 8.5 ImportJob photo fields; 9.3 and 9.10.
- v0.27 (2026-11-24): Owner testing (ADR 0055 to 0057). Kitchen form fields and scale resolution (BR-120, BR-121); per-ingredient weights (FR-TOOL-05, BR-122, BR-123); batch sizes and variations in one import file and Markdown clean-up (BR-124 to BR-127); staples: FR-SHOP-03 changed to "Check before you buy", new FR-SHOP-05 restock walk-through, BR-43 to BR-48. 7.2 adds `/manage/staples`, `/shopping/{id}/staples` and the Staple handler; 8.2 RecipeIngredient.Measure; 8.5 Staple, ShoppingStapleCheck and ShoppingLine columns; ACs 51 (revised), 52 to 54, 113 to 120, 125.
- v0.26 (2026-11-24): M9 drafts (ADR 0051 to 0054). FR-IMP-11, FR-IMP-12 (M10), FR-NUT-07, FR-OPS-06; BR-116 to BR-119; new section 5.10 (SEC-90 to SEC-95); NFR-10; 11.8 AC-101 to AC-112; 9.1 Python adapters row; 9.10 M9 and M10. NFR-02 and AC-90 drop Ubuntu 22.04 (ADR 0054).
- v0.25 (2026-11-24): UX-14 amendment — JSON-LD follows Safari HomeView and Google Recipe guidance (ADR 0050 amendment 1). Changelog renumbered (two v0.24 lines; v0.22 was on an unmerged branch).
- v0.24 (2026-11-23): Recipe JSON-LD (ADR 0050); SEC-23 allows that one data block.
- v0.23 (2026-11-23): UX-14 amendment — ingredient lines are paragraphs; recipe pages declare `og:type=article` with a description (ADR 0048 amendment 1).
- v0.22 (2026-11-23): BR-115 — a bare "oz" on a water-like liquid is fluid ounces when converted, scaled or summed (ADR 0049).
- v0.21 (2026-11-23): UX-14 browser reader mode on the recipe page (ADR 0048).

- v0.20 (2026-11-23): owner feedback on the dev build. UX-06: converted lines show the written text under the line instead of a dot and a tooltip. UX-13: the scale box's "More scaling options" is closed on every page load and its summary names the options in use.

- v0.19 (2026-11-23): UI alignment with PennyWarden (ADR 0047). UX-02 control sizes by pointer type; UX-04 15 px app pages; new UX-13 design system and screen-fit check; 7.1 navigation with icons (side bar, rail, bottom tab bar); 7.3 recipe header and actions.

- v0.18 (2026-11-23): M8 Hardening and v1.0.0, built unattended (ADR 0042 to 0046, for owner review). 7.2 adds `/account/login-2fa`. FR-HOME-02 rules: seasons by month with `Home:Hemisphere` (North by default), favorites are rated 5, "not cooked lately" is rated 4+ and 60 days; at most 4 per row and 8 in all (ADR 0044). AC-96 is checked with an in-page checker instead of axe-core, which is MPL-2.0 (ADR 0045). FR-EXP-08 stays deferred (ADR 0033, 0046).

- v0.17 (2026-11-23): M7 Operations, built unattended (ADR 0037 to 0041, for owner review). 8.5 AuditEntry.UserName; BackupRecord and BackupSchedule columns as built. BR-84: with no backup yet, the age counts from when health tracking began (ADR 0037). 9.5 installer flags `--restore-kit`, `--restore-passphrase-file`, `--no-firewall`; `recipewarden backup`, `restore`, `setup-token`. Data Protection keys are part of every backup (ADR 0038). Backup encryption format (ADR 0039). Restore and setup (ADR 0040). Audit through EF Core and the single LAN exception for outbound calls (ADR 0041).

- v0.16 (2026-11-23): M6 Nutrition and allergens (ADR 0034 to 0036; details for owner review). D-06 names SR Legacy as the bundled dataset; Foundation Foods can be applied later with the same importer. 7.2 adds `/manage/recipes/{id}/nutrition`. 8.2 NutritionFacts keeps manual and imported panels only (calculated on view); RecipeAllergen stores codes as text with Origin in the key. 8.3 NutrientRef columns, NutrientDataset, Food.NutrientRefId; no Allergen or FoodAllergen tables. 9.7 `per_serving` keys and allergen codes. 9.10: the dataset upload page moves to M7 and FR-NUT-06 to M8.
- v0.15 (2026-11-23): M5b AI exchange (ADR 0033, for owner review). Export for AI for a recipe, a collection or all recipes (7.2 adds `/recipes/export-ai`), with built-in goal templates; FR-EXP-08 (editable templates, prompt history) deferred. Import AI response saves a draft variant by default, keeps the original's source, adds the "Adapted with AI assistance" note, and can replace the original after a version check. 7.2 adds `/docs/recipe-md.schema.json`. The recipe page links variants and their parent.
- v0.14 (2026-11-23): M5 Output. ADR 0027 — M5 split; AI exchange becomes M5b (9.10). ADR 0028 — anonymous check-off with antiforgery and a per-IP limit, finished lists removed after 15 minutes, remembered names (D-10, 7.2). ADR 0029 — lists store each recipe's lines and merge on view; 8.5 shopping tables. ADR 0030 — seed shopping-v1 for sections, pantry and package sizes; Food.PackageName (8.3). ADR 0031 — cook mode ticks on the device, print and export follow the view, bulk export (7.2). ADR 0032 — smaller M5 decisions for owner review.
- v0.13 (2026-11-22): M4 Import. ADR 0022 — images re-encoded as WebP (2400 px) with a 640 px thumbnail; `/media` anonymous only for published recipes' images; 8.2 Image columns. ADR 0023 — step photos follow their step (8.2 Step note). ADR 0024 — browser-like User-Agent, paste fallback, imports run in the request; SEC-42 allows XHTML and caps after decompression. ADR 0025 — review page is the editor form; recipe-md reader and writer in Core; 9.7 optional keys; 8.5 ImportJob columns. ADR 0026 — AI parser moves to M8 (9.10). 7.2 import, review and media rows; 9.1 package names.
- v0.12 (2026-11-22): M3 Kitchen. BR-31 reworded — suggestions are evaluated on view without writes; measures apply at once and a new scale is an offer (ADR 0017 and amendment). ADR 0018 — planner uses spoons and cups only, weight first by Food.Form or precision. ADR 0019 — yields and container scaling. ADR 0020 — recipe pan field. ADR 0021 — inventory scope and standard-set seed. 7.2 adds `/manage/recipes/{id}/suggestions` and `/cooked`; 8.2 Recipe pan columns; 8.3 Food.Form; 8.4 InventorySnapshot.
- v0.11 (2026-11-22): M2 decisions. ADR 0012 — display planner (FR-MEAS-02, AC-32, AC-33), container scaling (FR-SCL-04 to 06) and pan sizes move to M3 (9.10); BR-27 egg wording by baking/precision. ADR 0013 — measurement seed from USDA public-domain data, foods linked on save; 8.2 FoodId note, 8.3 Food, FoodAlias, YieldConversion columns and SeedRun. ADR 0014 — scale and units in the query string; 7.2 `/account/theme` and `/account/preferences`; 8.5 UserPreference.Units. ADR 0015 — 8.2 Step.Title. ADR 0016 — tag picker. Traceability rows for FR-SCL and FR-MEAS updated.
- v0.10 (2026-11-21): AC-100 — account emails are checked (format, then duplicates) before a password is asked for, by the CLI, the account service and the installer.
- v0.9 (2026-11-21): servings and times accept ranges, and times accept hours (ADR 0010; BR-03, 8.2 *Max columns, FR-SRCH-02 filter on the high end). Built-in default tags (ADR 0011, FR-ORG-01).
- v0.8 (2026-11-20): M1 scope (ADR 0009) — images move to M4 and the "free of" filter (BR-53) to M6; drafts are not public; 8.2 adds RecipeIngredient.Name, Recipe.DeletedById, RecipeSlugAlias and normalized names for tags and collections. BR-02 — slugs follow the title and old published slugs redirect (ADR 0008). BR-11 — applies to any change away from Web.
- v0.7 (2026-11-20): NFR-02, AC-90 — Ubuntu 26.04 LTS supported (installer, container tests and a systemd test on an Ubuntu 26.04 runner).
- v0.6 (2026-11-20): 9.5 — one-command `curl | sudo bash` installer with checksum verification, upgrade with automatic rollback, installer-owned `network.json` (ADR 0007).
- v0.5 (2026-11-20): 9.8 and 9.9 — parallel tests and CI jobs, one aggregate required check `test` (ADR 0006).
- v0.4 (2026-11-20): repository made public (ADR 0005). 9.5 — server-side commands use only bash, curl, tar and sha256sum, never the GitHub CLI; 5.9 and 9.9 updated for a public repository (CodeQL available, no self-hosted runners).
- v0.3 (2026-11-18): 9.9 — branch flow `feature/*` → `develop` → `main` with development builds as GitHub pre-releases; `build.yml` replaces `release.yml`; `main` no longer requires linear history (ADR 0004).
- v0.2 (2026-11-17): decisions D-01 to D-12 settled.

## Sources

- [About GitHub's plans](https://docs.github.com/ko/get-started/learning-about-github/githubs-plans) — GitHub Pro: 3,000 Actions minutes and 2 GB Packages storage per month.
- [How use of GitHub Actions is measured](https://docs.github.com/en/enterprise-cloud@latest/billing/concepts/product-billing/github-actions) — artifacts, caches and Packages share one storage pool.
- [About GitHub's plans (Actions free cases)](https://docs.github.com/en/get-started/learning-about-github/githubs-plans) — self-hosted runners do not consume minutes.
- [Cannot enable CodeQL in a private repository](https://docs.github.com/en/code-security/reference/code-scanning/troubleshoot-analysis-errors/private-repository-enablement) — code scanning on private repos needs Team or Enterprise with Code Security.
- [USDA FoodData Central](https://fdc.nal.usda.gov/) — public domain, CC0 1.0; SR Legacy household portion weights give the seeded densities (ADR 0013).
- [USDA Table of Cooking Yields for Meat and Poultry, Release 2](https://www.ars.usda.gov/) — US government work; cooking-yield ranges for the seeded yield conversions (ADR 0013).

# ADR 0063: Import a recipe .zip with its images

- Status: Accepted (owner, 2026-12-13: zip accepted on the Import page and on Import AI response; at most 25 recipes
  per zip). Issue #53.
- Requirements: new FR-IMP-14, BR-137, AC-145 to AC-149; amends SEC-50, SEC-51; touches FR-IMP-04, FR-IMP-08,
  FR-EXP-05, 8.5 ImportJob, 9.7.
- Related: ADR 0022 (image re-encoding), ADR 0023 (step photos follow their step), ADR 0025 (review page, recipe-md
  reader in Core), ADR 0031 (export zips), ADR 0033 (AI exchange), ADR 0040 (archive checks), ADR 0058 (photos kept in
  the batch folder).

## Context
RecipeWarden exports a recipe as a `.zip` (`<slug>.md` and `images/…`, FR-EXP-02) and a collection or everything as
one `.zip` with a folder per recipe (FR-EXP-03), but it could not read either back. The file importer took only .md,
.txt, .docx and .pdf, and the recipe-md reader skipped image lines, so importing an export's .md by hand lost its
finish and step photos. The owner exported Swedish Meatballs (`image: images/finish.webp`, step images on steps 2 and
3) and asked for the zip to import with its images.

## Decision
- **Where (owner).** The Import page's Files form accepts `.zip` (one file of the 10). Import AI response accepts it
  too and saves the variant (or the replaced original) with the zip's images.
- **Layout.** Every `.md`, `.markdown` or `.txt` entry at most two folders deep is a recipe file, read with the normal
  readers (recipe-md first, loose Markdown by headings, the AI parser when FR-IMP-09 applies). `__MACOSX/` and hidden
  entries are skipped. Image paths are relative to the file's folder.
- **Image references (BR-137).** The recipe-md reader keeps `image:` and the first `![…](path)` line under each step
  (`<path with spaces>` and `"title"` forms allowed) as `ImportedRecipe.ImageRefs`. Only a zip import resolves them;
  a plain .md that names images gets the review warning "Import the export's .zip to bring them with it". A path that
  is a web address, absolute, has a query or fragment, or climbs above the zip's root is never opened.
- **Kept images.** Each image found is checked as an image upload (SEC-50 allow-list by extension and magic bytes,
  10 MB), re-encoded (SEC-52) and written to the import's batch folder as `zip-<n>.webp`; `ImportedRecipe.ZipImages`
  records them with each step's position and text. What is missing or refused becomes a review warning naming the
  path; the recipe always imports. The review page shows them, with "Save the images from the zip with the recipe"
  (ticked when there are any; stored in `ImportJob.KeepPhotos`, so no migration). `ImportSourceKind.Zip` is new; the
  column is text.
- **On save.** The finish image is set, then each step image goes to the saved step with the same text (each step used
  once), else to the same position when the number of steps is unchanged, else it is left out and counted in a notice
  on the recipe. Images are stored again through `ImageStore` (a second re-encode of a WebP, a small cost for one code
  path).
- **AI response.** The page joins the zip's recipe files as the reply (shown and posted as today), keeps the images in
  a new batch folder named by a random 128-bit id, and records per block the kept images and step count in
  `blocks.json` with its creation time. The form posts the id back; it is checked as 32 hex characters and never
  combined with request text into a path. If the joined reply would split into different blocks than the files, no
  images are kept (they could land on the wrong recipe).
- **Safety (SEC-50, SEC-51, SEC-54).** A zip is up to 50 MB (the file form's request limit is 64 MB). Before reading,
  the central directory must have at most 2,000 entries, at most 200 MB declared, no encrypted entry and only safe
  relative names (`ArchiveRules.CheckSafePath`, shared with restore). While reading, real bytes are counted: a recipe
  file at most 20 MB, an image at most 10 MB, 200 MB in all. Nothing is extracted to disk except the re-encoded images.
- **At most 25 recipes per zip (owner).** Each recipe is its own review page; a bigger zip is refused with "Split the
  export into collections of 25 recipes or fewer".
- **Purge.** Zip jobs' folders go with their jobs after 30 days (FR-IMP-08). An AI-response folder has no job; the
  purge removes batch folders no job uses once their `blocks.json` time (or, without one, the folder's time) is over
  30 days old.

## Consequences
- An export round-trips: Markdown fields as before (AC-14), plus the finish and step images.
- A recipe-md file written by hand or by an AI assistant can name images too, if the zip carries them.
- Card photos (`RecipeCardImage`) are not exported, so they do not round-trip; out of scope.
- Restoring a whole library (users, ratings, collections) stays backup/restore (3.11).

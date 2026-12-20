# ADR 0067: Photo import of a recipe across several pages or sides

- Status: Accepted (owner, 2026-12-19). Issue #78.
- Requirements: FR-IMP-13, W11; new BR-142 to BR-144; SEC-46 amended; AC-160 to AC-163.
- Amends ADR 0058 D2 (how the photos are chosen and ordered) and D4 (the instructions to the model).

## Context
The owner tested photo import on two pages of an old family cookbook (2026-12-19): the ingredients at the foot of one
page, the method at the top of the next. ADR 0058 already reads 1 to 4 photos as one recipe, but the test showed:

- The order was whatever the browser sent. There was one `<input multiple>` with no preview, and several file pickers
  (Windows, some Android phones) do not keep the click order. The model was always told the first photo is the front.
- A phone's "Take Photo" returns one picture, so a second side could not be taken from the form.
- Each page also showed parts of other recipes: the end of the previous method, with its "Makes about 6½ dozen", and
  the start of the next recipe's ingredients. The instructions said "one recipe… copy what is written".
- Family handwriting sat beside the printed amounts: a doubled batch in pencil and a tripled batch in ink. A "1"
  written beside "½ cup butter" reads as "1½ cup butter". That mistake is confident, so it is not marked `[unclear]`
  and BR-129 cannot stop it.

## Decision
- **Slots (BR-142).** The photo form has numbered slots, "Photo 1 (front)", "Photo 2 (back)", "Photo 3", "Photo 4";
  two show at first and "Add another photo" opens the next. Each slot takes one file (no `multiple`, no `capture`, so
  a phone offers the camera and the library), shows a thumbnail, and has Move up and Clear. The server receives the
  files in slot order and skips empty slots. Without script all four slots show.
- **Labels (BR-142).** With two or more photos, each image in the request follows a text part "Photo N of M", for
  both providers. A single photo has no label, so the request for one photo and the image test are unchanged.
- **Instructions (BR-143, BR-144).** The model is told the labels are in reading order; that a page may show parts of
  other recipes, and to write only the one that carries across the photos (or the one with the given title),
  ignoring other recipes' text, yields, ingredients and steps; and to use the printed amounts and wording, copying
  each handwritten amount or change into Notes as its own line starting "Handwritten:". A card handwritten
  throughout is simply the recipe.
- **Recipe title (owner, BR-143, SEC-46).** An optional "Recipe title" box. When filled, "The recipe is titled: …" is
  added to the user turn. It must be one line with no control characters and at most a title's length (200);
  otherwise the import is refused before anything is sent. It is kept beside the photos (`title-hint.txt` in the
  batch folder, purged with them after 30 days) so "Re-parse with AI" sends it again. The source name is never sent.
- **Handwriting stays in Notes (owner, BR-144).** Review lists each "Handwritten:" note line with the warning
  "Handwritten notes were found. Check the amounts against the photo". It only warns; it does not block saving.

## Options considered
- Handwritten amounts: keep in Notes (chosen), drop them (the app scales ×2 and ×3 itself), or let the Editor choose
  on review whether they replace the printed ones (a new review control, and still error-prone).
- Picking the recipe: an optional title hint (chosen); rely on the instructions alone; or a first AI call that lists
  the recipes on the page for the Editor to choose (two calls per import and a new step).

## Consequences
- The two existing protocol tests now expect the labels between images; a test pins that one photo has none.
- The labels add a few input tokens per photo; nothing else changes in cost or the 4 MB cap.
- The Editor's typed title is the only text from the form that reaches the AI host; SEC-46 says so.
- No new packages, no migration.

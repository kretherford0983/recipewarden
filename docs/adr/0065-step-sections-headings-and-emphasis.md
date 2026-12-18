# ADR 0065: Step sections, step headings and emphasis in step text

- Status: Accepted (owner, 2026-12-18). Issue #72.
- Requirements: FR-REC-01, FR-REC-02, FR-REC-03, FR-IMP-04, FR-IMP-06, FR-VIEW-01, FR-VIEW-02, SEC-22; new BR-138,
  BR-139, BR-140; AC-150 to AC-156. BR-127 amended.
- Amends: ADR 0015 items 2, 3 and 5 (headings from a bold first line or a bold lead-in; emphasis stripped).

## Context
The owner added rice steps under an imported pepper steak recipe, with "Pepper Steak" and "Rice" (then `**Pepper
Steak**` and `**Rice**`) as section names. Each became a numbered step. The only section marker was a short line
ending in ":", and the editor said nothing about it. While editing, the box also numbered straight through the
sections, though the recipe page restarts at 1 in each. The owner also wants to call out a part of a step ("every
time I make this I miss this part") with bold, italic or underline, which ADR 0015 ruled out (step text plain).

Options discussed: (a) only explain the colon; (b) bold or `##` as section markers, guessing Title Case lines too;
(c) a rich-text (WYSIWYG) editor; (d) the owner's proposal below. (c) would need a new library, store HTML that must
be sanitised, and break pasting and the existing parse rules.

## Decision (owner)
1. **The boxes stay plain text.** Markdown typed by hand is read on save; the toolbar buttons only insert it.
2. **Sections (BR-138):** a line `## Name` (also `##Name` and `### Name`) starts a section with its own numbered list.
   A short line ending in ":" still does, so saved recipes and pasted text keep working. The steps box writes
   sections back as `## Name` and numbers each section from 1.
3. **Step headings (BR-138):** `**Heading:**` at the start of a step, with the colon inside the bold (or right after
   it, `**Heading**:`), is the step's heading, also on a line of its own just before the step. The box writes
   `1. **Heading:**` with the text indented on the next line.
4. **Emphasis (BR-139):** any other `**bold**` (also `__bold__`, stored as `**`), `*italic*` and `++underline++`
   stays in the step text. A whole bold line without the colon, and a bold lead-in ending in "." (`**Sear.** Brown`),
   are bold text, not headings.
5. **The same rules everywhere,** imports included (URL, file, AI, photo). The owner chose this over keeping the old
   heading rules for imports, knowing that `**Char Corn**` before a step now becomes a bold step of its own.
6. **Ingredients (BR-140):** `## Name` is a group heading as well; "Name:" keeps working; the box writes `## Name`.
7. **Editor:** a toolbar with Section, Step heading, B, I and U above the steps box (Group heading only above
   ingredients). With a selection a button formats it; with none it inserts the markers with the cursor between them;
   Section and Step heading work on the current line; a second click takes the format off; Ctrl/Cmd+B, I, U.
   Steps get Edit / Preview tabs; ingredients keep their live list under the box.

## Details (Claude, within the decision)
- `StepFormat` (Core) reads text into runs. A marker counts only with a partner, and the text inside must not start
  or end with a space, so "2 * 3 * 4" and "C++" stay as typed. Headings and section names are plain.
- Pages build `<strong>`, `<em>` and `<u>` with `TagBuilder` around HTML-encoded text (`StepTextHtml`); no HTML is
  ever parsed from step text, so no sanitiser is needed and `Html.Raw` stays banned. Typed tags are shown as text.
- Search, JSON-LD and the timer and pan readers use the plain text; cook mode finds timers inside each run.
- recipe-md v1 export writes `**Heading:**`; its reader still takes `1. **Heading**` on a line of its own as the
  heading, so files exported before 1.1.1 import as they were exported. Loose Markdown imports keep removing
  single-asterisk italics (BR-127).
- The toolbar edits go through `insertText` where the browser has it, so Ctrl+Z undoes them. No new package.

## Consequences
- Saved recipes are unchanged: headings and sections live in their own columns. Opening one in the editor shows the
  new markers. Recipes where a section name was saved as a step are found by the one-time review (#73, ADR 0066).
- Plain "Rice" (no colon, no `##`) stays a step; it can't be told apart from a short step like "Rinse rice".
- Tests changed on purpose (owner decision): the ADR 0015 heading tests now use the colon; bold kept in step text;
  BR-127's bold line before a numbered item needs its colon; the steps box writes `## Name`.

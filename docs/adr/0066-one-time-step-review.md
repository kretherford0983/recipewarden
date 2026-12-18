# ADR 0066: A one-time review of saved steps after the upgrade to 1.1.1

- Status: Accepted (owner, 2026-12-18). Issue #73.
- Requirements: FR-REC-02; new BR-141; AC-157 to AC-159; 7.2 `/admin/step-review`; 8.5 two AppSetting keys.
- Related: ADR 0065 (step sections and headings, #72).

## Context
Before 1.1.1 a section name typed without a colon ("Pepper Steak", "Rice", or bold `**Rice**`, whose markers were
removed) was saved as a numbered step. ADR 0065 adds `## Name`, but recipes saved earlier still show the name as a
step. The owner asked that, when upgrading from an earlier version, the app review the existing recipes once and
flag those that may need updating. This should happen only for that upgrade, not on every start.

## Decision
- **Rule (BR-141, Core `StepReviewRules`):** a step is listed when it has no heading and no photo, is one to four
  Title Case words (minor words such as "and", "of", "the" may be lower case) with no digits, brackets or ending
  punctuation, and another step follows it in the same section. "Rinse rice" and "Gather all ingredients." are not
  listed; a capitalised one-word step between others ("Serve") is, which is why a person decides.
- **When:** a hosted service runs it on start. The first run reads every recipe (trash included), stores the listed
  recipes and their step names, and records `Review.StepSections.Done`. Later starts see the record and do nothing.
  A fresh install has no recipes, so its first start only records it. A failed run is logged and tried on the next
  start.
- **Storage:** two AppSetting rows (`Review.StepSections.Done`, `Review.StepSections.Flags` as JSON), not a new
  table, so there is no migration. Restoring a backup from before 1.1.1 brings back settings without the record, so
  the review runs once more on the next start, as that data is from before the change.
- **Nothing is changed automatically.** Admins see "N recipes may have a section name saved as a step" on /admin and
  /manage, linking to `/admin/step-review` (Admin only). Each row opens the editor. **Done** takes a recipe off the
  list, saving it in the editor does too, and **Clear all** ends the review. Done and Clear all are audited.

## Consequences
- The list can include false positives (a short Title Case step); Done removes them.
- Reviewing ingredients is out of scope: ingredient groups were already read from "Name:" lines.

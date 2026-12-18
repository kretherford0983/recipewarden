using RecipeWarden.Core.Import;
using RecipeWarden.Core.Recipes;

namespace RecipeWarden.Core.Tests;

/// <summary>
/// BR-138 to BR-140, ADR 0065 (#72): recipe-md v1 carries "## Name" groups, sections, "**Heading:**" headings and
/// emphasis; files exported before 1.1.1 ("1. **Heading**" on its own line) still import with their headings.
/// </summary>
[Trait("Req", "BR-138")]
[Trait("Req", "FR-IMP-04")]
public sealed class BR_138_RecipeMarkdownStepTests
{
    [Fact]
    [Trait("Req", "BR-139")]
    [Trait("Req", "BR-140")]
    public void Sections_headings_emphasis_and_hash_groups_survive_export_and_import()
    {
        var edit = new RecipeEdit
        {
            Title = "Pepper Steak With Rice",
            Servings = 6,
            SourceType = SourceType.Manual,
            IngredientsText = "## Pepper Steak\n3 pounds beef sirloin\n## Rice\n3 cups rice",
            StepsText = "## Pepper Steak\n1. **Sear:**\n   Brown the beef **in batches**.\n2. Cover and cook *low*.\n## Rice\n1. Rinse ++twice++.",
        };

        var md = RecipeMarkdown.Write(edit, slug: "pepper-steak");
        md.ShouldContain("### Pepper Steak");
        md.ShouldContain("1. **Sear:**");
        var read = RecipeMarkdown.Read(md).ShouldHaveSingleItem();

        StepTextRules.Split(read.Steps).ShouldBe(StepTextRules.Split(edit.StepsText));
        StepTextRules.Split(read.Steps).Select(s => s.SectionName).Distinct().ShouldBe(["Pepper Steak", "Rice"]);
        read.Ingredients.ShouldBe("Pepper Steak:\n3 pounds beef sirloin\nRice:\n3 cups rice");
    }

    [Fact]
    public void A_file_exported_before_1_1_1_keeps_its_step_headings()
    {
        const string md = """
            ---
            format: recipe-md/1
            title: Old Export
            ---

            # Old Export

            ## Ingredients

            - 1 cup flour

            ## Steps

            1. **Preheat oven**
               Heat to 350°F.
            2. Mix.
            """;

        var steps = StepTextRules.Split(RecipeMarkdown.Read(md).ShouldHaveSingleItem().Steps);

        steps.ShouldBe([new StepText(null, "Heat to 350°F.", "Preheat oven"), new StepText(null, "Mix.")]);
    }
}

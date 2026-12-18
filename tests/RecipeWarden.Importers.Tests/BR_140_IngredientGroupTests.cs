using RecipeWarden.Importers.Ingredients;

namespace RecipeWarden.Importers.Tests;

/// <summary>BR-140, ADR 0065 (#72): "## Name" is an ingredient group heading; "Name:" keeps working.</summary>
[Trait("Req", "BR-140")]
[Trait("Req", "FR-REC-01")]
public sealed class BR_140_IngredientGroupTests
{
    [Fact]
    [Trait("Req", "AC-156")]
    public void Hash_lines_and_colon_lines_are_both_groups()
    {
        var lines = IngredientLineParser.ParseList("## Pepper Steak\n3 pounds beef sirloin\n##Rice\n3 cups rice\n### **Topping**:\n1 tbsp butter\nFor the filling:\n3 apples");

        lines.Select(l => l.IsHeading ? "# " + l.GroupHeading : l.Ingredient!.Name).ShouldBe(
            ["# Pepper Steak", "beef sirloin", "# Rice", "rice", "# Topping", "butter", "# For the filling", "apples"]);
    }

    [Theory]
    [InlineData("#1 can tomatoes")]
    [InlineData("#### Too deep")]
    [InlineData("##")]
    [InlineData("## ")]
    public void Other_hash_lines_are_not_groups(string line)
    {
        IngredientLineParser.ParseList(line).Single().IsHeading.ShouldBeFalse();
    }

    [Fact]
    public void A_long_group_name_is_shortened_to_the_column()
    {
        IngredientLineParser.ParseList("## " + new string('g', 250)).Single().GroupHeading!.Length.ShouldBe(200);
    }
}

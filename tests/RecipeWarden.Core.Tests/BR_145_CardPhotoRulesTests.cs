using RecipeWarden.Core.AiParser;
using RecipeWarden.Core.Recipes;

namespace RecipeWarden.Core.Tests;

/// <summary>BR-145, ADR 0058 D7 (#79): recipe-card photos are added, reordered and removed on the recipe editor.</summary>
[Trait("Req", "BR-145")]
[Trait("Req", "FR-IMP-13")]
public sealed class BR_145_CardPhotoRulesTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(9, false)]
    [Trait("Req", "AC-164")]
    public void A_recipe_holds_up_to_the_photo_import_limit(int existing, bool ok)
    {
        CardPhotoRules.MaxCardPhotos.ShouldBe(PhotoImportRules.MaxPhotos);
        (CardPhotoRules.CheckAdd(existing) is null).ShouldBe(ok);
        if (!ok)
        {
            CardPhotoRules.CheckAdd(existing).ShouldBe(CardPhotoRules.TooMany);
        }
    }

    [Fact]
    [Trait("Req", "AC-165")]
    public void Move_swaps_with_the_neighbour_and_refuses_the_ends()
    {
        string[] cards = ["front", "back", "inside"];

        CardPhotoRules.Move(cards, 1, -1).ShouldBe(["back", "front", "inside"]);
        CardPhotoRules.Move(cards, 1, 1).ShouldBe(["front", "inside", "back"]);
        CardPhotoRules.Move(cards, 0, -1).ShouldBeNull("already first");
        CardPhotoRules.Move(cards, 2, 1).ShouldBeNull("already last");
        CardPhotoRules.Move(cards, 5, -1).ShouldBeNull();
        CardPhotoRules.Move(cards, -1, 1).ShouldBeNull();
        CardPhotoRules.Move(cards, 1, 2).ShouldBeNull("one place at a time");
        CardPhotoRules.Move(cards, 1, 0).ShouldBeNull();
        cards.ShouldBe(["front", "back", "inside"], "the input is not changed");
    }
}

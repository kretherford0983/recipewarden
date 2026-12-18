using RecipeWarden.Core.Recipes;

namespace RecipeWarden.Core.Tests;

/// <summary>BR-141, ADR 0066 (#73): which saved steps look like a section name saved as a step.</summary>
[Trait("Req", "BR-141")]
public sealed class BR_141_StepReviewRulesTests
{
    private static ReviewStep S(string text, string? section = null, string? title = null, bool image = false) =>
        new(section, title, text, image);

    [Fact]
    [Trait("Req", "AC-157")]
    public void The_owner_pepper_steak_recipe_lists_both_names()
    {
        ReviewStep[] steps =
        [
            S("Pepper Steak"),
            S("Gather all ingredients."),
            S("Sprinkle beef sirloin strips with garlic powder. Heat vegetable oil in a large skillet over medium heat, and sear beef strips until browned, about 5 minutes per side. Transfer to a slow cooker."),
            S("Dissolve bouillon cube in hot water in a small bowl, then whisk in cornstarch until smooth."),
            S("Pour into the slow cooker with beef strips. Stir in onion, green peppers, stewed tomatoes, soy sauce, sugar, and salt."),
            S("Cover and cook on High for 3 to 4 hours, or on Low for 6 to 8 hours."),
            S("Rice"),
            S("Rinse rice"),
            S("Combine Rice, Broth/Water and Butter in instant pot"),
            S("Set on High Pressure for 3 Minutes (turn off warming mode if available)"),
            S("When the timer goes off, let the pot sit for 10-minute Natural Pressure Release (NPR)"),
            S("Vent any remaining steam and open the lid."),
        ];

        StepReviewRules.SectionNames(steps).ShouldBe(["Pepper Steak", "Rice"]);
    }

    [Fact]
    [Trait("Req", "AC-157")]
    public void Bold_names_saved_before_the_upgrade_are_listed_too()
    {
        StepReviewRules.SectionNames([S("**Rice**"), S("Rinse rice")]).ShouldBe(["Rice"]);
    }

    [Theory]
    [Trait("Req", "AC-157")]
    [InlineData("Preheat the oven to 350°F.")]
    [InlineData("Serve.")]
    [InlineData("Rinse rice")]
    [InlineData("Bake 20 Minutes")]
    [InlineData("Chill (Overnight)")]
    [InlineData("Let It Rest For A Long While")]
    [InlineData("For the sauce:")]
    [InlineData("")]
    public void Ordinary_steps_are_not_listed(string text)
    {
        StepReviewRules.SectionNames([S(text), S("Then this.")]).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Rice")]
    [InlineData("Pepper Steak")]
    [InlineData("Salt and Pepper Rub")]
    [InlineData("Crust & Filling")]
    public void Title_case_names_look_like_names(string text)
    {
        StepReviewRules.LooksLikeName(text).ShouldBeTrue();
    }

    [Fact]
    public void A_name_needs_a_following_step_in_the_same_section_and_no_heading_or_photo()
    {
        StepReviewRules.SectionNames([S("Gather all ingredients."), S("Serve")]).ShouldBeEmpty();
        StepReviewRules.SectionNames([S("Rice", "Main"), S("Rinse rice", "Side")]).ShouldBeEmpty();
        StepReviewRules.SectionNames([S("Rice", title: "Prep"), S("Rinse rice")]).ShouldBeEmpty();
        StepReviewRules.SectionNames([S("Rice", image: true), S("Rinse rice")]).ShouldBeEmpty();
        StepReviewRules.SectionNames([]).ShouldBeEmpty();
    }
}

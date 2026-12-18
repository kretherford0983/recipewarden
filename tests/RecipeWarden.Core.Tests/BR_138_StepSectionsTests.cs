using RecipeWarden.Core.Recipes;

namespace RecipeWarden.Core.Tests;

/// <summary>
/// BR-138, ADR 0065 (#72): "## Name" sections that number from 1, "**Heading:**" step headings, and bold without the
/// colon kept as bold text.
/// </summary>
[Trait("Req", "BR-138")]
public sealed class BR_138_StepSectionsTests
{
    private const string PepperSteakLines =
        "Gather all ingredients.\n" +
        "Sprinkle beef sirloin strips with garlic powder. Sear until browned. Transfer to a slow cooker.\n" +
        "Dissolve bouillon cube in hot water, then whisk in cornstarch until smooth.\n" +
        "Pour into the slow cooker with beef strips. Stir in the rest.\n" +
        "Cover and cook on High for 3 to 4 hours, or on Low for 6 to 8 hours.\n";

    private const string RiceLines =
        "Rinse rice\n" +
        "Combine Rice, Broth/Water and Butter in instant pot\n" +
        "Set on High Pressure for 3 Minutes (turn off warming mode if available)\n" +
        "When the timer goes off, let the pot sit for 10-minute Natural Pressure Release (NPR)\n" +
        "Vent any remaining steam and open the lid.";

    [Theory]
    [Trait("Req", "AC-150")]
    [InlineData("## Pepper Steak\n", "##Rice\n")]
    [InlineData("### Pepper Steak\n", "### Rice\n")]
    [InlineData("Pepper Steak:\n", "Rice:\n")]
    [InlineData("## **Pepper Steak**\n", "## Rice:\n")]
    public void Section_lines_split_the_pepper_steak_recipe_into_two_numbered_lists(string first, string second)
    {
        var steps = StepTextRules.Split(first + PepperSteakLines + second + RiceLines);

        steps.Count.ShouldBe(10);
        steps.Take(5).ShouldAllBe(s => s.SectionName == "Pepper Steak");
        steps.Skip(5).ShouldAllBe(s => s.SectionName == "Rice");
        steps.ShouldNotContain(s => s.Text == "Pepper Steak" || s.Text == "Rice" || s.Text.Contains('#'));
        steps[5].Text.ShouldBe("Rinse rice");
    }

    [Fact]
    [Trait("Req", "AC-150")]
    public void A_plain_section_stays_one_step_per_line_when_another_section_is_numbered()
    {
        // Found on the owner's kind of recipe: imported plain steps, then a numbered rice section added below.
        var steps = StepTextRules.Split(
            "## Pepper Steak\nGather all ingredients.\n**Sear:** Brown the beef.\nCover and cook.\n## Rice\n1. **Sauté:**\n   Toast the rice.\n2. Cook 3 minutes.");

        steps.ShouldBe(
        [
            new StepText("Pepper Steak", "Gather all ingredients."),
            new StepText("Pepper Steak", "Brown the beef.", "Sear"),
            new StepText("Pepper Steak", "Cover and cook."),
            new StepText("Rice", "Toast the rice.", "Sauté"),
            new StepText("Rice", "Cook 3 minutes."),
        ]);
        StepTextRules.Split(StepTextRules.Join(steps)).ShouldBe(steps);
    }

    [Fact]
    [Trait("Req", "AC-150")]
    public void Plain_names_without_a_marker_stay_steps()
    {
        // Out of scope (#72): "Rice" can't be told apart from a short step like "Rinse rice".
        StepTextRules.Split("Rice\nRinse rice").Select(s => (s.SectionName, s.Text)).ShouldBe([(null, "Rice"), (null, "Rinse rice")]);
    }

    [Fact]
    [Trait("Req", "AC-151")]
    public void Sections_with_step_headings_keep_their_headings_and_number_from_one_in_the_box()
    {
        const string typed =
            "## Crust\n" +
            "1. **Make the dough:**\n   Cut the butter into the flour.\n" +
            "2. Chill for 1 hour.\n" +
            "## Filling\n" +
            "3. **Prep the apples:**\n   Peel and slice.\n" +
            "4. Toss with sugar and cinnamon.";

        var steps = StepTextRules.Split(typed);

        steps.ShouldBe(
        [
            new StepText("Crust", "Cut the butter into the flour.", "Make the dough"),
            new StepText("Crust", "Chill for 1 hour."),
            new StepText("Filling", "Peel and slice.", "Prep the apples"),
            new StepText("Filling", "Toss with sugar and cinnamon."),
        ]);
        var box = StepTextRules.Join(steps);
        box.ShouldBe(
            "## Crust\n" +
            "1. **Make the dough:**\n   Cut the butter into the flour.\n" +
            "2. Chill for 1 hour.\n" +
            "## Filling\n" +
            "1. **Prep the apples:**\n   Peel and slice.\n" +
            "2. Toss with sugar and cinnamon.");
        StepTextRules.Split(box).ShouldBe(steps);
    }

    [Fact]
    [Trait("Req", "AC-151")]
    public void Sections_without_headings_join_one_step_per_line()
    {
        var steps = new[] { new StepText("Pepper Steak", "Sear the beef."), new StepText("Rice", "Rinse rice") };

        var box = StepTextRules.Join(steps);

        box.ShouldBe("## Pepper Steak\nSear the beef.\n## Rice\nRinse rice");
        StepTextRules.Split(box).ShouldBe(steps);
    }

    [Theory]
    [Trait("Req", "AC-152")]
    [InlineData("1. **Rinse:**\n   Rinse the rice until the water runs clear.")]
    [InlineData("1. **Rinse**:\n   Rinse the rice until the water runs clear.")]
    [InlineData("1. **Rinse:** Rinse the rice until the water runs clear.")]
    [InlineData("1. **Rinse**: Rinse the rice until the water runs clear.")]
    [InlineData("**Rinse:**\n1. Rinse the rice until the water runs clear.")]
    [InlineData("**Rinse:** Rinse the rice until the water runs clear.")]
    [InlineData("**Rinse:**\nRinse the rice until the water runs clear.")]
    public void A_bold_heading_with_a_colon_is_the_step_heading(string typed)
    {
        StepTextRules.Split(typed).Single().ShouldBe(new StepText(null, "Rinse the rice until the water runs clear.", "Rinse"));
    }

    [Fact]
    [Trait("Req", "AC-152")]
    public void A_bold_first_line_without_the_colon_is_bold_text_in_the_step()
    {
        var steps = StepTextRules.Split("3) **Brown the meat**\nAdd the meat in batches and cook until browned (3-4 minutes)");

        steps.Single().ShouldBe(new StepText(null, "**Brown the meat** Add the meat in batches and cook until browned (3-4 minutes)"));
    }

    [Theory]
    [Trait("Req", "AC-152")]
    [InlineData("1. **Sear.** Brown the meat.", "**Sear.** Brown the meat.")]
    [InlineData("1. **Do not** overmix the batter.", "**Do not** overmix the batter.")]
    [InlineData("1. Stir __gently__ for a minute.", "Stir **gently** for a minute.")]
    public void Bold_without_the_colon_stays_in_the_text(string typed, string text)
    {
        StepTextRules.Split(typed).Single().ShouldBe(new StepText(null, text));
    }

    [Fact]
    [Trait("Req", "AC-152")]
    public void A_bold_line_before_a_step_without_the_colon_is_a_step_of_its_own()
    {
        // Owner, 2026-12-18 (#72): the same rule everywhere, imports included.
        StepTextRules.Split("**Char Corn**\n\n1. Heat a skillet.").Select(s => (s.Title, s.Text))
            .ShouldBe([(null, "**Char Corn**"), (null, "Heat a skillet.")]);
    }

    [Fact]
    public void Headings_and_section_names_are_plain()
    {
        var step = StepTextRules.Split("## *Rice*\n1. **Sauté the rice:**\n   Stir **often**.").Single();

        step.ShouldBe(new StepText("Rice", "Stir **often**.", "Sauté the rice"));
    }

    [Fact]
    public void A_heading_line_followed_by_a_section_does_not_swallow_it()
    {
        StepTextRules.Split("**Rest:**\n## Serve\nPlate.").Select(s => (s.SectionName, s.Title, s.Text))
            .ShouldBe([(null, null, "**Rest:**"), ("Serve", null, "Plate.")]);
    }

    [Fact]
    public void Very_long_section_names_are_shortened_to_the_column()
    {
        var name = new string('a', 250);
        StepTextRules.Split("## " + name + "\nStir.").Single().SectionName!.Length.ShouldBe(200);
    }
}

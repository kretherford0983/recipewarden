using RecipeWarden.Core.Recipes;

namespace RecipeWarden.Core.Tests;

/// <summary>BR-139, ADR 0065 (#72): bold, italic and underline in step text are read as runs, never as HTML.</summary>
[Trait("Req", "BR-139")]
public sealed class BR_139_StepFormatTests
{
    [Fact]
    [Trait("Req", "AC-153")]
    public void Bold_italic_and_underline_become_runs()
    {
        StepFormat.Runs("Stir **gently**, *never* ++whisk++.").ShouldBe(
        [
            new TextRun("Stir "),
            new TextRun("gently", Bold: true),
            new TextRun(", "),
            new TextRun("never", Italic: true),
            new TextRun(" "),
            new TextRun("whisk", Underline: true),
            new TextRun("."),
        ]);
    }

    [Fact]
    [Trait("Req", "AC-153")]
    public void Emphasis_can_nest()
    {
        StepFormat.Runs("**Do *not* stir**").ShouldBe(
        [
            new TextRun("Do ", Bold: true),
            new TextRun("not", Bold: true, Italic: true),
            new TextRun(" stir", Bold: true),
        ]);
        StepFormat.Runs("*a **b** c*").ShouldBe(
        [
            new TextRun("a ", Italic: true),
            new TextRun("b", Bold: true, Italic: true),
            new TextRun(" c", Italic: true),
        ]);
    }

    [Theory]
    [Trait("Req", "AC-153")]
    [InlineData("2 * 3 * 4")]
    [InlineData("Write C++ code")]
    [InlineData("A lone ** marker")]
    [InlineData("**open but never closed")]
    [InlineData("* not a list item *")]
    [InlineData("Fill in ____ here")]
    [InlineData("<b>tags</b> stay text")]
    public void Markers_without_a_partner_or_hugging_spaces_stay_as_typed(string text)
    {
        StepFormat.Runs(text).ShouldBe([new TextRun(text)]);
        StepFormat.Plain(text).ShouldBe(text);
        StepFormat.HasEmphasis(text).ShouldBeFalse();
    }

    [Theory]
    [InlineData("Stir **gently** for *2 minutes*.", "Stir gently for 2 minutes.")]
    [InlineData("Bake at ++350°F++ for __25 minutes__.", "Bake at 350°F for 25 minutes.")]
    [InlineData("**Do *not* stir**", "Do not stir")]
    public void Plain_removes_the_markers(string text, string plain)
    {
        StepFormat.Plain(text).ShouldBe(plain);
        StepFormat.HasEmphasis(text).ShouldBeTrue();
    }

    [Fact]
    public void Underscore_bold_is_written_with_asterisks()
    {
        StepFormat.Normalize("Stir __gently__ and __slowly__.").ShouldBe("Stir **gently** and **slowly**.");
        StepFormat.Normalize("snake_case_name").ShouldBe("snake_case_name");
    }

    [Fact]
    public void Empty_text_has_no_runs()
    {
        StepFormat.Runs(null).ShouldBeEmpty();
        StepFormat.Runs(string.Empty).ShouldBeEmpty();
        StepFormat.Plain(null).ShouldBe(string.Empty);
    }

    [Fact]
    public void Deep_nesting_and_long_text_finish()
    {
        var deep = string.Concat(Enumerable.Repeat("*a **b ++c ", 20)) + "x";
        StepFormat.Plain(deep).Length.ShouldBeGreaterThan(0);

        var stars = string.Concat(Enumerable.Repeat("*a ", 1300));
        StepFormat.Plain(stars).ShouldBe(stars);
    }
}

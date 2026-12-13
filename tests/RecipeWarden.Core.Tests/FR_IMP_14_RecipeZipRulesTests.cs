using RecipeWarden.Core.Import;
using RecipeWarden.Core.Recipes;

namespace RecipeWarden.Core.Tests;

/// <summary>
/// FR-IMP-14, BR-137, SEC-51, SEC-54, ADR 0063: recipe .zip rules (entry checks, which files are recipes, image paths,
/// where step images go on save) and the recipe-md reader keeping image references.
/// </summary>
[Trait("Req", "FR-IMP-14")]
public sealed class FR_IMP_14_RecipeZipRulesTests
{
    private const string Exported = """
        ---
        format: recipe-md/1
        title: Lemon Soup
        slug: lemon-soup
        servings: 4
        image: images/finish.webp
        ---

        # Lemon Soup

        ## Ingredients

        - 1 cup red lentils

        ## Steps

        ### Base
        1. Simmer the lentils.
           ![Step 1](images/step-01.webp)
        2. **Finish**
           Add the lemon.
        3. Serve.
           ![Step 3](<images/step 03.webp> "Plated")
        """;

    [Fact]
    [Trait("Req", "BR-137")]
    public void The_reader_keeps_the_finish_image_and_each_step_image_with_its_step()
    {
        var recipe = RecipeMarkdown.Read(Exported).ShouldHaveSingleItem();

        recipe.ImageRefs.ShouldNotBeNull();
        recipe.ImageRefs.Finish.ShouldBe("images/finish.webp");
        recipe.ImageRefs.Steps.ShouldBe([
            new StepImageRef(0, "Simmer the lentils.", "images/step-01.webp"),
            new StepImageRef(2, "Serve.", "images/step 03.webp"),
        ]);
        recipe.ImageRefs.All.ShouldBe(["images/finish.webp", "images/step-01.webp", "images/step 03.webp"]);
        StepTextRules.Split(recipe.Steps).Count.ShouldBe(3);
        recipe.Steps!.ShouldNotContain("![");
    }

    [Fact]
    [Trait("Req", "BR-137")]
    public void An_image_before_the_first_step_or_a_second_one_on_a_step_is_ignored_and_no_images_means_null()
    {
        var md = """
            ---
            format: recipe-md/1
            title: Tea
            ---
            ## Steps

            ![Loose](images/loose.webp)
            1. Boil water.
               ![A](a.webp)
               ![B](b.webp)
            """;
        var recipe = RecipeMarkdown.Read(md).ShouldHaveSingleItem();
        recipe.ImageRefs!.Finish.ShouldBeNull();
        recipe.ImageRefs.Steps.ShouldBe([new StepImageRef(0, "Boil water.", "a.webp")]);

        RecipeMarkdown.Read("---\nformat: recipe-md/1\ntitle: Plain\n---\n## Steps\n\n1. Stir.\n").ShouldHaveSingleItem().ImageRefs.ShouldBeNull();
    }

    [Fact]
    [Trait("Req", "BR-137")]
    public void What_the_writer_names_the_reader_finds_again()
    {
        var edit = new RecipeEdit
        {
            Title = "Round Trip",
            IngredientsText = "1 cup flour",
            StepsText = StepTextRules.Join([new StepText(null, "Mix."), new StepText("Bake", "Bake it.", "Oven"), new StepText("Bake", "Cool.")]),
        };
        var md = RecipeMarkdown.Write(edit, "round-trip", finishImage: "images/finish.webp", stepImages: [null, "images/step-02.webp", "images/step-03.webp"]);

        var refs = RecipeMarkdown.Read(md).ShouldHaveSingleItem().ImageRefs!;
        refs.Finish.ShouldBe("images/finish.webp");
        refs.Steps.Select(s => (s.Index, s.StepText, s.Path)).ShouldBe([(1, "Bake it.", "images/step-02.webp"), (2, "Cool.", "images/step-03.webp")]);
    }

    [Fact]
    [Trait("Req", "SEC-54")]
    [Trait("Req", "AC-148")]
    public void Unsafe_or_encrypted_entries_and_too_many_or_too_large_are_refused()
    {
        RecipeZipRules.CheckEntries([new("soup.md", 10, false), new("images/finish.webp", 10, false), new("images/", 0, false)]).ShouldBeNull();

        RecipeZipRules.CheckEntries([new("../evil.md", 1, false)]).ShouldStartWith("The .zip is not accepted:");
        RecipeZipRules.CheckEntries([new("/etc/passwd", 1, false)]).ShouldStartWith("The .zip is not accepted:");
        RecipeZipRules.CheckEntries([new("a\\b.md", 1, false)]).ShouldStartWith("The .zip is not accepted:");
        RecipeZipRules.CheckEntries([new("C:x.md", 1, false)]).ShouldStartWith("The .zip is not accepted:");
        RecipeZipRules.CheckEntries([new("soup.md", 1, true)]).ShouldBe(RecipeZipRules.Encrypted);
        RecipeZipRules.CheckEntries([new("soup.md", -1, false)]).ShouldBe(RecipeZipRules.Damaged);
        RecipeZipRules.CheckEntries(Enumerable.Range(0, 2001).Select(i => new ZipEntryInfo($"{i}.md", 1, false)).ToList())
            .ShouldBe(RecipeZipRules.TooManyEntries);
        RecipeZipRules.CheckEntries([new("a.md", RecipeZipRules.MaxUnpackedBytes, false), new("b.md", 1, false)])
            .ShouldBe(RecipeZipRules.TooBigUnpacked);
    }

    [Theory]
    [InlineData("soup.md", true)]
    [InlineData("soup.MARKDOWN", true)]
    [InlineData("notes.txt", true)]
    [InlineData("lemon-soup/lemon-soup.md", true)]
    [InlineData("export/lemon-soup/lemon-soup.md", true)]
    [InlineData("a/b/c/deep.md", false)]
    [InlineData("__MACOSX/._soup.md", false)]
    [InlineData(".hidden/soup.md", false)]
    [InlineData("._soup.md", false)]
    [InlineData("soup.docx", false)]
    [InlineData("images/finish.webp", false)]
    [InlineData("folder/", false)]
    public void Recipe_files_are_text_files_up_to_two_folders_deep(string name, bool expected)
    {
        RecipeZipRules.IsDocument(name).ShouldBe(expected);
    }

    [Theory]
    [InlineData("soup.md", "images/finish.webp", "images/finish.webp")]
    [InlineData("lemon-soup/lemon-soup.md", "images/finish.webp", "lemon-soup/images/finish.webp")]
    [InlineData("lemon-soup/lemon-soup.md", "./images/./step-01.webp", "lemon-soup/images/step-01.webp")]
    [InlineData("lemon-soup/lemon-soup.md", "../shared/finish.webp", "shared/finish.webp")]
    [InlineData("soup.md", "images/step%2001.webp", "images/step 01.webp")]
    [InlineData("soup.md", "../finish.webp", null)]
    [InlineData("soup.md", "/images/finish.webp", null)]
    [InlineData("soup.md", "https://example.com/finish.webp", null)]
    [InlineData("soup.md", "data:image/png;base64,AAAA", null)]
    [InlineData("soup.md", "images\\finish.webp", null)]
    [InlineData("soup.md", "images/finish.webp?x=1", null)]
    [InlineData("soup.md", "%2e%2e/finish.webp", null)]
    [InlineData("soup.md", "  ", null)]
    public void Image_paths_resolve_inside_the_zip_relative_to_their_file(string document, string reference, string? expected)
    {
        RecipeZipRules.ResolveImage(document, reference).ShouldBe(expected);
    }

    [Fact]
    public void Stored_names_are_the_only_names_opened_from_the_batch_folder()
    {
        RecipeZipRules.StoredName(7).ShouldBe("zip-7.webp");
        RecipeZipRules.IsStoredName("zip-7.webp").ShouldBeTrue();
        RecipeZipRules.IsStoredName("zip-12345.webp").ShouldBeTrue();
        RecipeZipRules.IsStoredName("zip-.webp").ShouldBeFalse();
        RecipeZipRules.IsStoredName("zip-1.raw").ShouldBeFalse();
        RecipeZipRules.IsStoredName("../zip-1.webp").ShouldBeFalse();
        RecipeZipRules.IsStoredName("zip-1/x.webp").ShouldBeFalse();
        RecipeZipRules.IsStoredName(null).ShouldBeFalse();
    }

    [Fact]
    [Trait("Req", "AC-145")]
    public void Step_images_follow_their_step_text_then_their_position_when_the_count_is_unchanged()
    {
        StepImageRef[] images = [new(0, "Simmer the lentils.", "zip-1.webp"), new(2, "Serve.", "zip-2.webp")];

        // Unchanged: same positions.
        RecipeZipRules.PlaceStepImages(images, ["Simmer the lentils.", "Add the lemon.", "Serve."], 3).Placed
            .ShouldBe([(0, "zip-1.webp"), (2, "zip-2.webp")]);

        // A step was added at the top: the text finds them.
        RecipeZipRules.PlaceStepImages(images, ["Rinse.", "Simmer  the lentils.", "Add the lemon.", "Serve."], 3).Placed
            .ShouldBe([(1, "zip-1.webp"), (3, "zip-2.webp")]);

        // A step was reworded: same count, so its position is kept.
        RecipeZipRules.PlaceStepImages(images, ["Simmer the lentils.", "Add the lemon.", "Serve hot."], 3).Placed
            .ShouldBe([(0, "zip-1.webp"), (2, "zip-2.webp")]);

        // Reworded and the count changed: left out and counted.
        var (placed, unplaced) = RecipeZipRules.PlaceStepImages(images, ["Simmer the lentils.", "Serve hot."], 3);
        placed.ShouldBe([(0, "zip-1.webp")]);
        unplaced.ShouldBe(1);
        RecipeZipRules.StepImagesLeftOut(1).ShouldStartWith("One step image");
        RecipeZipRules.StepImagesLeftOut(2).ShouldStartWith("2 step images");
    }

    [Fact]
    [Trait("Req", "BR-137")]
    public void Warnings_name_the_path()
    {
        RecipeZipRules.MissingImage("images/step-03.webp").ShouldBe("images/step-03.webp is not in the zip, so it was not imported");
        RecipeZipRules.RefusedImage("images/a.gif", "Only JPEG, PNG and WebP images can be uploaded").ShouldContain("images/a.gif");
        RecipeZipRules.UnusableImage("https://x.example/a.jpg").ShouldContain("not a path inside the zip");
    }
}

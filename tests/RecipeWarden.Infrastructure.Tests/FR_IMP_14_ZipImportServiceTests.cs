using System.IO.Compression;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RecipeWarden.Core.Import;
using RecipeWarden.Core.Recipes;
using RecipeWarden.Core.Security;
using RecipeWarden.Infrastructure.AiExchange;
using RecipeWarden.Infrastructure.Import;
using RecipeWarden.Infrastructure.Recipes;
using RecipeWarden.Tests.Shared;

namespace RecipeWarden.Infrastructure.Tests;

/// <summary>
/// FR-IMP-14, BR-137, SEC-51, SEC-52, SEC-54, ADR 0063: recipe .zip import end to end — the exporter's zip comes back
/// with its finish and step images, a bulk zip gives one draft per recipe, missing images warn, unsafe zips are
/// refused with nothing written, and Import AI response saves a variant with the zip's images.
/// </summary>
[Trait("Req", "FR-IMP-14")]
public sealed class FR_IMP_14_ZipImportServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string ThreeSteps = StepTextRules.Join([
        new StepText(null, "Simmer the lentils."), new StepText(null, "Add the lemon."), new StepText(null, "Serve hot.")]);

    /// <summary>A published recipe with a finish image and photos on steps 1 and 3.</summary>
    private static async Task<int> AddWithImagesAsync(RecipeTestScope t, string title)
    {
        var saved = await t.AddAsync(title, "1 cup red lentils\n1 lemon, juiced", ThreeSteps);
        var (finish, _) = await t.Images.SaveAsync(TestImages.Jpeg(400, 300), null, RecipeTestScope.UserId, Ct);
        var (step1, _) = await t.Images.SaveAsync(TestImages.Png(200, 100), null, RecipeTestScope.UserId, Ct);
        var (step3, _) = await t.Images.SaveAsync(TestImages.Jpeg(120, 90), null, RecipeTestScope.UserId, Ct);
        (await t.Recipes.SetFinishImageAsync(saved.Id, finish, RecipeTestScope.UserId, Ct)).ShouldBeTrue();
        (await t.Recipes.SetStepImageAsync(saved.Id, 0, step1, RecipeTestScope.UserId, Ct)).ShouldBeTrue();
        (await t.Recipes.SetStepImageAsync(saved.Id, 2, step3, RecipeTestScope.UserId, Ct)).ShouldBeTrue();
        return saved.Id;
    }

    private static async Task<byte[]> ExportAsync(RecipeTestScope t, int id)
    {
        using var output = new MemoryStream();
        (await t.Exporter.WriteZipAsync(output, id, null, Ct)).ShouldBeTrue();
        return output.ToArray();
    }

    private static byte[] Zip(params (string Name, byte[] Bytes)[] entries)
    {
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, bytes) in entries)
            {
                using var s = zip.CreateEntry(name).Open();
                s.Write(bytes);
            }
        }

        return output.ToArray();
    }

    private static byte[] Text(string s) => Encoding.UTF8.GetBytes(s);

    private static string Md(string title, string slug, string? image = null, string? stepImage = null) => $"""
        ---
        format: recipe-md/1
        title: {title}
        slug: {slug}
        servings: 2
        {(image is null ? string.Empty : "image: " + image)}
        ---

        # {title}

        ## Ingredients

        - 1 cup rice

        ## Steps

        1. Rinse the rice.
        {(stepImage is null ? string.Empty : "   ![Step 1](" + stepImage + ")")}
        2. Cook it.
        """;

    private static ImportFile File(string name, byte[] bytes) => new(name, new MemoryStream(bytes), bytes.Length);

    private static RecipeEdit EditFrom(ImportReview review) => new()
    {
        Title = review.Recipe.Title,
        Servings = 4,
        IngredientsText = review.Recipe.Ingredients,
        StepsText = review.Recipe.Steps,
        WantsPublish = true,
    };

    [Fact]
    [Trait("Req", "AC-145")]
    [Trait("Req", "SEC-52")]
    public async Task An_exported_zip_imports_with_its_finish_and_step_images_on_the_right_steps()
    {
        await using var t = await RecipeTestScope.CreateAsync();
        var original = await AddWithImagesAsync(t, "Lemon Lentil Soup");
        var zip = await ExportAsync(t, original);

        var start = await t.Import.StartFilesAsync([File("lemon-lentil-soup.zip", zip)], RecipeTestScope.UserId, Ct);

        start.Error.ShouldBeNull();
        start.FileProblems.ShouldBeEmpty();
        var review = (await t.Import.GetReviewAsync(start.JobIds.ShouldHaveSingleItem(), Ct))!;
        review.Kind.ShouldBe(ImportSourceKind.Zip);
        review.SourceRef.ShouldBe("lemon-lentil-soup.zip/lemon-lentil-soup.md");
        review.Recipe.Title.ShouldBe("Lemon Lentil Soup");
        review.Recipe.ImageRefs.ShouldBeNull();
        review.Warnings.ShouldNotContain(w => w.Message == RecipeZipRules.ImagesNeedZip);
        review.Duplicate.ShouldNotBeNull(); // FR-IMP-07 still applies
        review.KeepPhotos.ShouldBeTrue();
        var kept = review.Recipe.ZipImages.ShouldNotBeNull();
        kept.Finish.ShouldNotBeNull();
        kept.Steps.Select(s => s.Index).ShouldBe([0, 2]);
        foreach (var n in Enumerable.Range(0, 3))
        {
            var path = (await t.Import.ZipImagePathAsync(review.JobId, n, Ct)).ShouldNotBeNull();
            UploadRules.SniffImage(await System.IO.File.ReadAllBytesAsync(path, Ct)).ShouldBe(UploadKind.Webp);
        }

        (await t.Import.ZipImagePathAsync(review.JobId, 3, Ct)).ShouldBeNull();
        (await t.Import.ZipImagePathAsync(review.JobId, -1, Ct)).ShouldBeNull();

        var saved = await t.Import.SaveAsync(review.JobId, EditFrom(review), false, saveAnyway: true, keepPhotos: true, RecipeTestScope.UserId, Ct);

        saved.Outcome!.Status.ShouldBe(SaveStatus.Saved);
        saved.ImageWarning.ShouldBeNull();
        var copy = (await t.Recipes.GetForEditAsync(saved.Outcome.Id, Ct))!;
        copy.FinishImageId.ShouldNotBeNull();
        copy.StepPhotos.Select(s => s.ImageId is not null).ShouldBe([true, false, true]);
        var orig = (await t.Recipes.GetForEditAsync(original, Ct))!;
        copy.FinishImageId.ShouldNotBe(orig.FinishImageId); // a new stored image, re-encoded (SEC-52)
        (await t.Db.Images.CountAsync(Ct)).ShouldBe(6);
    }

    [Fact]
    [Trait("Req", "AC-145")]
    public async Task Step_images_follow_their_steps_when_the_editor_adds_a_step_and_are_counted_when_lost()
    {
        await using var t = await RecipeTestScope.CreateAsync();
        var zip = await ExportAsync(t, await AddWithImagesAsync(t, "Moving Steps"));
        var start = await t.Import.StartFilesAsync([File("moving.zip", zip)], RecipeTestScope.UserId, Ct);
        var review = (await t.Import.GetReviewAsync(start.JobIds[0], Ct))!;

        // A new first step, and step 3 reworded: step 1's photo follows its text; step 3's is left out (count changed).
        var edit = EditFrom(review) with
        {
            StepsText = StepTextRules.Join([new StepText(null, "Rinse."), new StepText(null, "Simmer the lentils."),
                new StepText(null, "Add the lemon."), new StepText(null, "Serve in bowls.")]),
        };
        var saved = await t.Import.SaveAsync(review.JobId, edit, false, true, true, RecipeTestScope.UserId, Ct);

        saved.ImageWarning.ShouldBe(RecipeZipRules.StepImagesLeftOut(1));
        (await t.Recipes.GetForEditAsync(saved.Outcome!.Id, Ct))!.StepPhotos.Select(s => s.ImageId is not null).ShouldBe([false, true, false, false]);
    }

    [Fact]
    [Trait("Req", "AC-146")]
    public async Task A_bulk_export_gives_one_draft_per_recipe_each_with_its_own_images()
    {
        await using var t = await RecipeTestScope.CreateAsync();
        var ids = new List<int> { await AddWithImagesAsync(t, "Soup One"), await AddWithImagesAsync(t, "Soup Two"), (await t.AddAsync("Plain Three")).Id };
        using var bulk = new MemoryStream();
        await t.Exporter.WriteBulkZipAsync(bulk, ids, Ct);

        var start = await t.Import.StartFilesAsync([File("recipes.zip", bulk.ToArray())], RecipeTestScope.UserId, Ct);

        start.JobIds.Count.ShouldBe(3);
        start.FileProblems.ShouldBeEmpty();
        var reviews = new List<ImportReview>();
        foreach (var id in start.JobIds)
        {
            reviews.Add((await t.Import.GetReviewAsync(id, Ct))!);
        }

        reviews.Select(r => r.Recipe.Title).Order().ShouldBe(["Plain Three", "Soup One", "Soup Two"]);
        reviews.ShouldAllBe(r => r.Batch.Count == 3);
        reviews.Single(r => r.Recipe.Title == "Plain Three").Recipe.ZipImages.ShouldBeNull();
        var one = reviews.Single(r => r.Recipe.Title == "Soup One").Recipe.ZipImages!.All;
        var two = reviews.Single(r => r.Recipe.Title == "Soup Two").Recipe.ZipImages!.All;
        one.Count.ShouldBe(3);
        two.Count.ShouldBe(3);
        one.Intersect(two).ShouldBeEmpty(); // each recipe's images are its own files
    }

    [Fact]
    [Trait("Req", "AC-147")]
    [Trait("Req", "BR-137")]
    public async Task Missing_refused_or_outside_images_warn_and_unticking_saves_none()
    {
        await using var t = await RecipeTestScope.CreateAsync();
        var md = Md("Rice", "rice", image: "images/finish.webp", stepImage: "images/step-01.webp") + "\n3. Eat.\n   ![x](../../etc/passwd)\n";
        var zip = Zip(("rice.md", Text(md)), ("images/step-01.webp", Text("not an image")));

        var start = await t.Import.StartFilesAsync([File("rice.zip", zip)], RecipeTestScope.UserId, Ct);

        var review = (await t.Import.GetReviewAsync(start.JobIds.ShouldHaveSingleItem(), Ct))!;
        review.Warnings.Select(w => w.Message).ShouldContain(RecipeZipRules.MissingImage("images/finish.webp"));
        review.Warnings.Select(w => w.Message).ShouldContain(m => m.StartsWith("images/step-01.webp was not imported:", StringComparison.Ordinal));
        review.Warnings.Select(w => w.Message).ShouldContain(RecipeZipRules.UnusableImage("../../etc/passwd"));
        review.Recipe.ZipImages.ShouldBeNull();
        review.KeepPhotos.ShouldBeFalse();

        var withImage = Zip(("rice.md", Text(Md("Rice Two", "rice-two", image: "images/finish.png"))), ("images/finish.png", TestImages.Png()));
        var second = await t.Import.StartFilesAsync([File("rice2.zip", withImage)], RecipeTestScope.UserId, Ct);
        var review2 = (await t.Import.GetReviewAsync(second.JobIds[0], Ct))!;
        review2.Recipe.ZipImages!.Finish.ShouldNotBeNull();
        var saved = await t.Import.SaveAsync(review2.JobId, EditFrom(review2), false, false, keepPhotos: false, RecipeTestScope.UserId, Ct);
        saved.Outcome!.Status.ShouldBe(SaveStatus.Saved);
        (await t.Recipes.GetForEditAsync(saved.Outcome.Id, Ct))!.FinishImageId.ShouldBeNull();
        (await t.Db.Images.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    [Trait("Req", "BR-137")]
    public async Task A_plain_md_that_names_images_says_to_import_the_zip()
    {
        await using var t = await RecipeTestScope.CreateAsync();
        var start = await t.Import.StartFilesAsync([File("rice.md", Text(Md("Rice", "rice", image: "images/finish.webp")))], RecipeTestScope.UserId, Ct);
        var review = (await t.Import.GetReviewAsync(start.JobIds[0], Ct))!;
        review.Kind.ShouldBe(ImportSourceKind.Markdown);
        review.Warnings.Select(w => w.Message).ShouldContain(RecipeZipRules.ImagesNeedZip);
    }

    [Theory]
    [Trait("Req", "AC-148")]
    [Trait("Req", "SEC-54")]
    [InlineData("slip")]
    [InlineData("absolute")]
    [InlineData("encrypted")]
    [InlineData("entries")]
    [InlineData("recipes")]
    [InlineData("empty")]
    [InlineData("damaged")]
    public async Task Unsafe_or_oversized_zips_are_refused_and_nothing_is_written(string kind)
    {
        await using var t = await RecipeTestScope.CreateAsync();
        var md = Text(Md("Rice", "rice"));
        var (zip, expected) = kind switch
        {
            "slip" => (Zip(("../rice.md", md)), "The .zip is not accepted:"),
            "absolute" => (Zip(("/tmp/rice.md", md)), "The .zip is not accepted:"),
            "encrypted" => (Encrypt(Zip(("rice.md", md))), RecipeZipRules.Encrypted),
            "entries" => (Zip(Enumerable.Range(0, RecipeZipRules.MaxEntries + 1).Select(i => ($"f/{i}.txt", "x"u8.ToArray())).ToArray()), RecipeZipRules.TooManyEntries),
            "recipes" => (Zip(Enumerable.Range(0, RecipeZipRules.MaxRecipes + 1).Select(i => ($"r{i}.md", Text(Md("Rice " + i, "rice-" + i)))).ToArray()), RecipeZipRules.TooManyRecipes),
            "empty" => (Zip(("images/a.webp", TestImages.Png())), RecipeZipRules.NoDocuments),
            _ => ("PK\u0003\u0004 not really a zip at all"u8.ToArray(), RecipeZipRules.Damaged),
        };

        var start = await t.Import.StartFilesAsync([File("bad.zip", zip)], RecipeTestScope.UserId, Ct);

        start.JobIds.ShouldBeEmpty();
        start.Error.ShouldNotBeNull().ShouldStartWith(expected);
        (await t.Db.ImportJobs.CountAsync(Ct)).ShouldBe(0);
        (Directory.Exists(t.Data.ImportsDirectory) ? Directory.GetFileSystemEntries(t.Data.ImportsDirectory) : []).ShouldBeEmpty();
    }

    [Fact]
    [Trait("Req", "SEC-51")]
    public async Task A_recipe_file_over_20_MB_inside_the_zip_is_reported_and_the_rest_imports()
    {
        await using var t = await RecipeTestScope.CreateAsync();
        var big = new byte[UploadRules.MaxDocumentBytes + 1];
        Array.Fill(big, (byte)'a');
        var zip = Zip(("a-big.md", big), ("rice.md", Text(Md("Rice", "rice"))));

        var start = await t.Import.StartFilesAsync([File("mixed.zip", zip)], RecipeTestScope.UserId, Ct);

        start.JobIds.ShouldHaveSingleItem();
        start.FileProblems.ShouldBe([new FileProblem("mixed.zip/a-big.md", UploadRules.DocumentTooBig)]);
    }

    [Fact]
    [Trait("Req", "AC-149")]
    public async Task Import_AI_response_reads_a_zip_and_saves_the_variant_with_its_images()
    {
        await using var t = await RecipeTestScope.CreateAsync();
        var original = await AddWithImagesAsync(t, "Adapted Soup");
        var slug = (await t.Recipes.GetForEditAsync(original, Ct))!.Slug;
        var zip = await ExportAsync(t, original);
        var (upload, error) = await UploadValidator.ReadDocumentAsync(new MemoryStream(zip), "adapted.zip", zip.Length, Ct);
        error.ShouldBeNull();

        var read = await t.Ai.ReadZipAsync(upload!, Ct);

        read.Error.ShouldBeNull();
        read.Reply.ShouldNotBeNull().ShouldContain("format: recipe-md/1");
        var blocks = (await t.Ai.ZipBlocksAsync(read.ZipId, Ct)).ShouldNotBeNull();
        blocks.ShouldHaveSingleItem().Images!.All.Count.ShouldBe(3);
        (await t.Ai.ZipImagePathAsync(read.ZipId, 0, 2, Ct)).ShouldNotBeNull();
        (await t.Ai.ZipImagePathAsync(read.ZipId, 0, 3, Ct)).ShouldBeNull();
        (await t.Ai.ZipImagePathAsync(read.ZipId, 1, 0, Ct)).ShouldBeNull();
        (await t.Ai.ZipImagePathAsync("../x", 0, 0, Ct)).ShouldBeNull();
        (await t.Ai.ZipBlocksAsync("not-an-id", Ct)).ShouldBeNull();

        var items = await t.Ai.ReviewAsync(read.Reply, slug, Ct);
        items.ShouldHaveSingleItem().CanSave.ShouldBeTrue();
        var saved = await t.Ai.SaveAsync(read.Reply, 0, slug, AiSaveMode.Variant, false, items[0].Original!.Version, RecipeTestScope.UserId,
            false, read.ZipId, keepImages: true, Ct);

        saved.Outcome.Status.ShouldBe(SaveStatus.Saved);
        saved.ImageWarning.ShouldBeNull();
        saved.Outcome.Id.ShouldNotBe(original);
        var variant = (await t.Recipes.GetForEditAsync(saved.Outcome.Id, Ct))!;
        variant.FinishImageId.ShouldNotBeNull();
        variant.StepPhotos.Select(s => s.ImageId is not null).ShouldBe([true, false, true]);

        // Without the box, the variant has no images.
        var plain = await t.Ai.SaveAsync(read.Reply, 0, slug, AiSaveMode.Variant, false, items[0].Original!.Version, RecipeTestScope.UserId,
            false, read.ZipId, keepImages: false, Ct);
        (await t.Recipes.GetForEditAsync(plain.Outcome.Id, Ct))!.FinishImageId.ShouldBeNull();
    }

    [Fact]
    [Trait("Req", "FR-IMP-08")]
    public async Task An_AI_response_zip_folder_with_no_job_is_purged_after_30_days()
    {
        var clock = new ManualClock();
        await using var t = await RecipeTestScope.CreateAsync(clock);
        var zip = Zip(("rice.md", Text(Md("Rice", "rice", image: "images/finish.png"))), ("images/finish.png", TestImages.Png()));
        var (upload, _) = await UploadValidator.ReadDocumentAsync(new MemoryStream(zip), "rice.zip", zip.Length, Ct);
        var read = await t.Ai.ReadZipAsync(upload!, Ct);
        var folder = Path.Combine(t.Data.ImportsDirectory, read.ZipId.ShouldNotBeNull());
        Directory.Exists(folder).ShouldBeTrue();

        await t.Import.PurgeAsync(Ct);
        Directory.Exists(folder).ShouldBeTrue();
        clock.Advance(TimeSpan.FromDays(31));
        await t.Import.PurgeAsync(Ct);
        Directory.Exists(folder).ShouldBeFalse();
    }

    [Fact]
    public async Task An_AI_response_zip_without_recipes_or_images_or_too_long_is_handled()
    {
        await using var t = await RecipeTestScope.CreateAsync();
        async Task<AiZipRead> Read(byte[] zip)
        {
            var (upload, error) = await UploadValidator.ReadDocumentAsync(new MemoryStream(zip), "x.zip", zip.Length, Ct);
            error.ShouldBeNull();
            return await t.Ai.ReadZipAsync(upload!, Ct);
        }

        (await Read(Zip(("images/a.webp", TestImages.Png())))).Error.ShouldBe(RecipeZipRules.NoDocuments);
        var noImages = await Read(Zip(("rice.md", Text(Md("Rice", "rice")))));
        noImages.Error.ShouldBeNull();
        noImages.ZipId.ShouldBeNull();
        noImages.Reply.ShouldNotBeNull();
        (await Read(Zip(("big.md", Text(new string('a', 600 * 1024)))))).Error.ShouldBe(AiExchangeService.ReplyTooLong);
        (await Read(Zip(Enumerable.Range(0, 26).Select(i => ($"r{i}.md", Text(Md("R" + i, "r-" + i)))).ToArray()))).Error
            .ShouldBe(RecipeZipRules.TooManyRecipes);
    }

    /// <summary>Sets the "encrypted" flag on every entry (local and central headers); the data is untouched.</summary>
    private static byte[] Encrypt(byte[] zip)
    {
        var bytes = (byte[])zip.Clone();
        for (var i = 0; i + 8 < bytes.Length; i++)
        {
            if (bytes[i] == 'P' && bytes[i + 1] == 'K' && bytes[i + 2] == 3 && bytes[i + 3] == 4)
            {
                bytes[i + 6] |= 1;
            }
            else if (bytes[i] == 'P' && bytes[i + 1] == 'K' && bytes[i + 2] == 1 && bytes[i + 3] == 2)
            {
                bytes[i + 8] |= 1;
            }
        }

        return bytes;
    }
}

using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using RecipeWarden.Core.Import;

namespace RecipeWarden.Web.Tests;

/// <summary>
/// FR-IMP-14, BR-137, ADR 0063: a recipe .zip on the Import page (review shows its images, saving keeps them) and on
/// Import AI response (the variant gets them). The image handlers are Editor-only.
/// </summary>
[Trait("Req", "FR-IMP-14")]
public sealed class FR_IMP_14_ZipImportPageTests(RecipeWardenFactory factory) : IClassFixture<RecipeWardenFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Md(string title, string? slug = null) => $"""
        ---
        format: recipe-md/1
        title: {title}
        slug: {slug ?? "zip-rice"}
        servings: 2
        image: images/finish.png
        ---

        # {title}

        ## Ingredients

        - 1 cup rice

        ## Steps

        1. Rinse the rice.
           ![Step 1](images/step-01.jpg)
        2. Cook it.
        """;

    private static byte[] Zip(string md) => Zip(("recipe.md", Encoding.UTF8.GetBytes(md)), ("images/finish.png", Png()), ("images/step-01.jpg", Jpeg()));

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

    private static byte[] Jpeg() => WebTestHelpers.SampleJpeg(80, 60);

    private static byte[] Png()
    {
        using var bitmap = new SkiaSharp.SKBitmap(50, 40);
        bitmap.Erase(new SkiaSharp.SKColor(200, 80, 40));
        using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }

    [Fact]
    [Trait("Req", "AC-145")]
    public async Task A_zip_is_reviewed_with_its_images_and_saved_with_them()
    {
        using var editor = await factory.SignInAsync("zip-1@example.com");
        var form = await editor.GetStringAsync("/manage/import", Ct);
        form.ShouldContain("accept=\".md,.markdown,.txt,.docx,.pdf,.zip\"");
        form.ShouldContain("data-zip-max-bytes=\"52428800\"");

        var posted = await editor.PostFilesAsync("/manage/import?handler=Files", [("files", "zip-rice.zip", Zip(Md("Zip Rice")))]);
        posted.StatusCode.ShouldBe(HttpStatusCode.Redirect, await posted.TextAsync());
        var review = posted.Headers.Location!.ToString();
        var page = WebUtility.HtmlDecode(await editor.GetStringAsync(review, Ct));
        page.ShouldContain("Images from the zip");
        page.ShouldContain("Save the images from the zip with the recipe");
        page.ShouldContain("alt=\"Finished dish\"");
        page.ShouldContain("alt=\"Step 1\"");

        var image = await editor.GetAsync(review + "?handler=ZipImage&n=1", Ct);
        image.StatusCode.ShouldBe(HttpStatusCode.OK);
        image.Content.Headers.ContentType!.MediaType.ShouldBe("image/webp");
        (await editor.GetAsync(review + "?handler=ZipImage&n=2", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        using (var anonymous = factory.CreateHttpsClient())
        {
            (await anonymous.GetAsync(review + "?handler=ZipImage&n=0", Ct)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        }

        var saved = await editor.PostFormAsync(review,
            ("Input.Title", "Zip Rice"), ("Input.Servings", "2"), ("Input.Ingredients", "1 cup rice"), ("Input.Steps", "Rinse the rice.\nCook it."),
            ("Input.SourceType", "Manual"), ("KeepPhotos", "true"), ("Action", "publish"));
        saved.StatusCode.ShouldBe(HttpStatusCode.Redirect, await saved.TextAsync());
        var slug = saved.Headers.Location!.ToString();
        slug.ShouldBe("/recipes/zip-rice");
        var html = await editor.GetStringAsync(slug, Ct);
        Regex.IsMatch(html, "class=\"finish-image\" src=\"/media/[0-9a-f]{32}\"").ShouldBeTrue();
    }

    [Fact]
    [Trait("Req", "AC-148")]
    public async Task A_bad_zip_is_refused_with_its_reason()
    {
        using var editor = await factory.SignInAsync("zip-2@example.com");
        var slip = await editor.PostFilesAsync("/manage/import?handler=Files", [("files", "bad.zip", Zip(("../x.md", Encoding.UTF8.GetBytes(Md("X")))))]);
        slip.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        WebUtility.HtmlDecode(await slip.TextAsync()).ShouldContain("The .zip is not accepted:");

        var empty = await editor.PostFilesAsync("/manage/import?handler=Files", [("files", "empty.zip", Zip(("images/a.png", Png())))]);
        WebUtility.HtmlDecode(await empty.TextAsync()).ShouldContain(RecipeZipRules.NoDocuments);
    }

    [Fact]
    [Trait("Req", "AC-149")]
    public async Task Import_AI_response_takes_a_zip_and_the_variant_gets_its_images()
    {
        using var editor = await factory.SignInAsync("zip-3@example.com");
        var slug = await editor.AddRecipeAsync("Zip Parent Rice", "1 cup rice", "Rinse the rice.\nCook it.");
        (await editor.GetStringAsync("/manage/import/ai-response", Ct)).ShouldContain("accept=\".md,.txt,.zip,");

        var read = await editor.PostFilesAsync("/manage/import/ai-response?handler=Read", [("file", "adapted.zip", Zip(Md("Zip Parent Rice", slug)))], ("parent", slug));
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = WebUtility.HtmlDecode(await read.TextAsync());
        html.ShouldContain("Images from the zip");
        html.ShouldContain("Save the images from the zip with it");
        var zip = Regex.Match(html, "name=\"zip\" value=\"([0-9a-f]{32})\"").Groups[1].Value;
        zip.ShouldNotBeEmpty();
        var version = Regex.Match(html, "name=\"version\" value=\"(\\d+)\"").Groups[1].Value;
        var reply = Regex.Match(html, "<textarea name=\"reply\" hidden aria-hidden=\"true\">(.*?)</textarea>", RegexOptions.Singleline).Groups[1].Value;
        reply.ShouldContain("format: recipe-md/1");

        var image = await editor.GetAsync($"/manage/import/ai-response?handler=ZipImage&zip={zip}&block=0&n=0", Ct);
        image.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await editor.GetAsync("/manage/import/ai-response?handler=ZipImage&zip=..%2F..&block=0&n=0", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var save = await editor.PostFormAsync("/manage/import/ai-response?handler=Save", ("parent", slug), ("block", "0"), ("version", version),
            ("mode", "publish"), ("reply", reply), ("zip", zip), ("keepImages", "true"));
        save.StatusCode.ShouldBe(HttpStatusCode.Redirect, await save.TextAsync());
        var variant = await editor.GetStringAsync(save.Headers.Location!.ToString(), Ct);
        variant.ShouldContain("Variant of");
        Regex.IsMatch(variant, "class=\"finish-image\" src=\"/media/[0-9a-f]{32}\"").ShouldBeTrue();
    }
}

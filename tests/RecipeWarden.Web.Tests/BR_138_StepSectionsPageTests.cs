using System.Net;

namespace RecipeWarden.Web.Tests;

/// <summary>
/// BR-138 to BR-140, ADR 0065 (#72): "## Name" sections and groups, "**Heading:**" step headings, bold, italic and
/// underline in steps (encoded, SEC-22), the Steps Preview tab and the editor toolbar markup.
/// </summary>
[Trait("Req", "BR-138")]
[Trait("Req", "FR-REC-02")]
public sealed class BR_138_StepSectionsPageTests(RecipeWardenFactory factory) : IClassFixture<RecipeWardenFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private const string PepperSteak =
        "## Pepper Steak\nGather all ingredients.\nSear the beef strips.\nCover and cook on High for 3 to 4 hours.\n" +
        "##Rice\nRinse rice\nSet on High Pressure for 3 Minutes";

    [Fact]
    [Trait("Req", "AC-150")]
    [Trait("Req", "AC-151")]
    public async Task Sections_are_shown_as_separate_lists_and_the_box_writes_them_with_hashes()
    {
        using var editor = await factory.SignInAsync("sections-page@example.com");
        var slug = await editor.AddRecipeAsync("Pepper Steak With Rice", steps: PepperSteak);

        var page = WebUtility.HtmlDecode(await editor.GetStringAsync("/recipes/" + slug, Ct));
        page.ShouldContain("<h3>Pepper Steak</h3>");
        page.ShouldContain("<h3>Rice</h3>");
        page.ShouldNotContain("<p>Pepper Steak</p>");
        page.ShouldNotContain("<p>Rice</p>");

        var id = await factory.RecipeIdAsync(slug);
        var form = WebUtility.HtmlDecode(await editor.GetStringAsync($"/manage/recipes/{id}/edit", Ct));
        form.ShouldContain("## Pepper Steak\nGather all ingredients.\nSear the beef strips.\nCover and cook on High for 3 to 4 hours.\n## Rice\nRinse rice\n");
    }

    [Fact]
    [Trait("Req", "BR-139")]
    [Trait("Req", "AC-153")]
    [Trait("Req", "SEC-22")]
    public async Task Bold_italic_and_underline_are_shown_on_the_page_print_and_cook_mode_and_tags_stay_text()
    {
        using var editor = await factory.SignInAsync("emphasis-page@example.com");
        var slug = await editor.AddRecipeAsync("Emphasis Stew", steps: "Stir **gently**, *never* ++whisk++ <b>for 2 minutes</b>.");

        foreach (var path in new[] { "/recipes/" + slug, "/recipes/" + slug + "/print", "/recipes/" + slug + "/cook" })
        {
            var html = await editor.GetStringAsync(path, Ct);
            html.ShouldContain("<strong>gently</strong>", customMessage: path);
            html.ShouldContain("<em>never</em>", customMessage: path);
            html.ShouldContain("<u>whisk</u>", customMessage: path);
            html.ShouldContain("&lt;b&gt;", customMessage: path);
            html.ShouldNotContain("<b>for", customMessage: path);
            html.ShouldNotContain("**gently**", customMessage: path);
        }
    }

    [Fact]
    [Trait("Req", "BR-139")]
    public async Task Cook_mode_keeps_the_timer_inside_bold_text()
    {
        using var editor = await factory.SignInAsync("emphasis-cook@example.com");
        var slug = await editor.AddRecipeAsync("Timer Bold", steps: "Simmer **for 10 minutes** then serve.");

        var html = await editor.GetStringAsync("/recipes/" + slug + "/cook", Ct);
        html.ShouldContain("data-seconds=\"600\"");
        html.ShouldContain("class=\"cook-timer\" data-seconds=\"600\"");
        html.ShouldNotContain("**");
    }

    [Fact]
    [Trait("Req", "BR-139")]
    [Trait("Req", "UX-14")]
    public async Task Shared_data_has_no_emphasis_markers()
    {
        using var editor = await factory.SignInAsync("emphasis-jsonld@example.com");
        var slug = await editor.AddRecipeAsync("Plain Data Bake", steps: "Bake **until golden**.");

        var html = WebUtility.HtmlDecode(await editor.GetStringAsync("/recipes/" + slug, Ct));
        html.ShouldContain("\"text\":\"Bake until golden.\"");
    }

    [Fact]
    [Trait("Req", "AC-155")]
    public async Task The_preview_shows_sections_headings_and_emphasis_without_saving()
    {
        using var editor = await factory.SignInAsync("steps-preview@example.com");
        var token = await RecipeWardenFactory.GetAntiforgeryTokenAsync(editor, "/manage");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/manage/recipes/new?handler=StepsPreview")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Input.Steps"] = "## Crust\n1. **Make the dough:**\n   Cut in the **cold** butter.\n## Filling\n1. Toss <i>apples</i>.",
            }),
        };
        request.Headers.Add("HX-Request", "true");
        request.Headers.Add("RequestVerificationToken", token);

        var response = await editor.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = await response.TextAsync();
        html.ShouldContain("<h3>Crust</h3>");
        html.ShouldContain("<h3>Filling</h3>");
        html.ShouldContain("<strong class=\"step-title\">Make the dough</strong>");
        html.ShouldContain("Cut in the <strong>cold</strong> butter.");
        html.ShouldContain("&lt;i&gt;apples&lt;/i&gt;");
        html.ShouldNotContain("<i>apples");
    }

    [Fact]
    [Trait("Req", "AC-155")]
    [Trait("Req", "SEC-30")]
    public async Task The_preview_needs_the_antiforgery_token()
    {
        using var editor = await factory.SignInAsync("steps-preview-csrf@example.com");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/manage/recipes/new?handler=StepsPreview")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["Input.Steps"] = "Mix." }),
        };

        var response = await editor.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    [Trait("Req", "AC-154")]
    [Trait("Req", "AC-155")]
    public async Task The_editor_has_the_toolbars_tabs_and_help()
    {
        using var editor = await factory.SignInAsync("steps-toolbar@example.com");
        var html = await editor.GetStringAsync("/manage/recipes/new", Ct);

        html.ShouldContain("data-md-toolbar=\"Input_Steps\"");
        html.ShouldContain("data-md-toolbar=\"Input_Ingredients\"");
        foreach (var kind in new[] { "section", "heading", "bold", "italic", "underline" })
        {
            html.ShouldContain($"data-md=\"{kind}\"");
        }

        html.ShouldContain("role=\"tablist\"");
        html.ShouldContain("handler=StepsPreview");
        html.ShouldContain("Sections, step headings and emphasis");
    }

    [Fact]
    [Trait("Req", "BR-140")]
    [Trait("Req", "AC-156")]
    public async Task Ingredient_groups_read_hashes_and_the_box_writes_them_with_hashes()
    {
        using var editor = await factory.SignInAsync("groups-page@example.com");
        var slug = await editor.AddRecipeAsync("Apple Pie Groups", ingredients: "## For the crust\n1 cup flour\nFor the filling:\n3 apples");

        var page = WebUtility.HtmlDecode(await editor.GetStringAsync("/recipes/" + slug, Ct));
        page.ShouldContain("For the crust");
        page.ShouldNotContain("## For the crust");

        var id = await factory.RecipeIdAsync(slug);
        var form = WebUtility.HtmlDecode(await editor.GetStringAsync($"/manage/recipes/{id}/edit", Ct));
        form.ShouldContain("## For the crust\n1 cup flour\n## For the filling\n3 apples");
    }
}

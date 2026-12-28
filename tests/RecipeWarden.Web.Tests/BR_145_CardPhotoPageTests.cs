using System.Net;
using System.Text.RegularExpressions;
using RecipeWarden.Core.Recipes;
using RecipeWarden.Core.Security;

namespace RecipeWarden.Web.Tests;

/// <summary>BR-145, AC-164 to AC-166, ADR 0058 D7 (#79): recipe-card photos on the recipe editor.</summary>
[Trait("Req", "BR-145")]
[Trait("Req", "FR-IMP-13")]
public sealed partial class BR_145_CardPhotoPageTests(RecipeWardenFactory factory) : IClassFixture<RecipeWardenFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [GeneratedRegex("<div class=\"recipe-cards\">.*?</div>", RegexOptions.Singleline)]
    private static partial Regex CardStrip();

    [GeneratedRegex("/media/([0-9a-f]{32})/thumb")]
    private static partial Regex Thumb();

    private static List<string> Cards(string recipePage) =>
        [.. Thumb().Matches(CardStrip().Match(recipePage).Value).Select(m => m.Groups[1].Value)];

    [Fact]
    [Trait("Req", "AC-164")]
    [Trait("Req", "AC-165")]
    public async Task An_editor_adds_reorders_and_removes_card_photos_and_the_recipe_page_follows()
    {
        using var editor = await factory.SignInAsync("card-1@example.com", AppRoles.Editor);
        var slug = await editor.AddRecipeAsync("Grandma's Pound Cake");
        var id = await factory.RecipeIdAsync(slug);
        var url = $"/manage/recipes/{id}/edit";

        var panel = await editor.GetStringAsync(url, Ct);
        panel.ShouldContain("Recipe card photos");
        panel.ShouldContain("handler=CardPhoto");

        for (var i = 0; i < CardPhotoRules.MaxCardPhotos; i++)
        {
            var added = await editor.PostFilesAsync(url + "?handler=CardPhoto", [("photo", $"card{i}.jpg", WebTestHelpers.SampleJpeg(400 + i, 300))]);
            added.StatusCode.ShouldBe(HttpStatusCode.Redirect, await added.TextAsync());
            added.Headers.Location!.ToString().ShouldBe(url + "#card-photos");
        }

        var fifth = await editor.PostFilesAsync(url + "?handler=CardPhoto", [("photo", "card5.jpg", WebTestHelpers.SampleJpeg(500, 300))]);
        fifth.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        WebUtility.HtmlDecode(await fifth.TextAsync()).ShouldContain(CardPhotoRules.TooMany);
        (await editor.GetStringAsync(url, Ct)).ShouldNotContain("id=\"card-photo\"", customMessage: "no add form once the recipe has four");

        using var reader = factory.CreateHttpsClient();
        var order = Cards(await reader.GetStringAsync("/recipes/" + slug, Ct));
        order.Count.ShouldBe(4);

        (await editor.PostFormAsync(url + "?handler=MoveCardPhoto", ("position", "3"), ("delta", "-1"))).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Cards(await reader.GetStringAsync("/recipes/" + slug, Ct)).ShouldBe([order[0], order[1], order[3], order[2]]);
        (await editor.PostFormAsync(url + "?handler=MoveCardPhoto", ("position", "0"), ("delta", "-1"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await editor.PostFormAsync(url + "?handler=RemoveCardPhoto", ("position", "0"))).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Cards(await reader.GetStringAsync("/recipes/" + slug, Ct)).ShouldBe([order[1], order[3], order[2]]);
        (await editor.PostFormAsync(url + "?handler=RemoveCardPhoto", ("position", "9"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await editor.GetStringAsync(url, Ct)).ShouldContain("id=\"card-photo\"", customMessage: "room for another again");
    }

    [Fact]
    [Trait("Req", "AC-164")]
    [Trait("Req", "SEC-50")]
    public async Task A_bad_card_photo_is_refused_with_the_reason()
    {
        using var editor = await factory.SignInAsync("card-2@example.com", AppRoles.Editor);
        var id = await factory.RecipeIdAsync(await editor.AddRecipeAsync("Refused Card"));

        var refused = await editor.PostFilesAsync($"/manage/recipes/{id}/edit?handler=CardPhoto", [("photo", "card.gif", "GIF89a"u8.ToArray())]);

        refused.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        WebUtility.HtmlDecode(await refused.TextAsync()).ShouldContain(UploadRules.ImageNotAllowed);
    }

    [Fact]
    [Trait("Req", "AC-166")]
    [Trait("Req", "SEC-30")]
    public async Task Anonymous_readers_get_no_controls_and_the_handlers_refuse_them()
    {
        using var editor = await factory.SignInAsync("card-3@example.com", AppRoles.Editor);
        var slug = await editor.AddRecipeAsync("Guarded Card Cake");
        var id = await factory.RecipeIdAsync(slug);
        (await editor.PostFilesAsync($"/manage/recipes/{id}/edit?handler=CardPhoto", [("photo", "card.jpg", WebTestHelpers.SampleJpeg())]))
            .StatusCode.ShouldBe(HttpStatusCode.Redirect);

        using var reader = factory.CreateHttpsClient();
        var page = await reader.GetStringAsync("/recipes/" + slug, Ct);
        Cards(page).Count.ShouldBe(1);
        page.ShouldNotContain("CardPhoto");

        foreach (var handler in new[] { "CardPhoto", "MoveCardPhoto", "RemoveCardPhoto" })
        {
            using var form = new FormUrlEncodedContent([new("position", "0"), new("delta", "1")]);
            var response = await reader.PostAsync($"/manage/recipes/{id}/edit?handler={handler}", form, Ct);
            ((int)response.StatusCode).ShouldNotBeInRange(200, 299, handler);
            (response.Headers.Location?.ToString() ?? string.Empty).ShouldNotContain("/edit", Case.Sensitive, handler);
        }

        // Signed in but without the antiforgery token, the editor's own post is refused too (SEC-30).
        using var bare = new FormUrlEncodedContent([new("position", "0")]);
        (await editor.PostAsync($"/manage/recipes/{id}/edit?handler=RemoveCardPhoto", bare, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Cards(await reader.GetStringAsync("/recipes/" + slug, Ct)).Count.ShouldBe(1);
    }
}

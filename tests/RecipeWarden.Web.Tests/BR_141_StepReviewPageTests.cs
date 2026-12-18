using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RecipeWarden.Core.Security;
using RecipeWarden.Infrastructure.Recipes;
using RecipeWarden.Infrastructure.Settings;

namespace RecipeWarden.Web.Tests;

/// <summary>BR-141, ADR 0066, AC-159 (#73): the Admin's list of recipes from the one-time step review.</summary>
[Trait("Req", "BR-141")]
[Trait("Req", "AC-159")]
public sealed class BR_141_StepReviewPageTests(RecipeWardenFactory factory) : IClassFixture<RecipeWardenFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private const string Legacy = "Pepper Steak\nSear the beef.\nCover and cook.\nRice\nRinse rice\nCook 3 minutes.";

    /// <summary>The startup run already happened on an empty site; run it again as if upgrading now.</summary>
    private async Task RunReviewAgainAsync()
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SettingsStore>().SetAsync(SettingKeys.StepReviewDone, null, Ct);
        (await scope.ServiceProvider.GetRequiredService<StepReviewService>().RunOnceAsync(Ct)).ShouldBeTrue();
    }

    [Fact]
    public async Task Admins_see_the_notice_and_list_done_and_saving_take_recipes_off_and_clear_all_ends_it()
    {
        using var editor = await factory.SignInAsync("review-editor@example.com");
        var first = await factory.RecipeIdAsync(await editor.AddRecipeAsync("Review Pepper Steak", steps: Legacy));
        var second = await factory.RecipeIdAsync(await editor.AddRecipeAsync("Review Second Steak", steps: Legacy));
        var third = await factory.RecipeIdAsync(await editor.AddRecipeAsync("Review Third Steak", steps: Legacy));
        await RunReviewAgainAsync();

        using var admin = await factory.SignInAsync("review-admin@example.com", AppRoles.Admin);
        var dashboard = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin", Ct));
        dashboard.ShouldContain("may have a section name saved as a step");
        WebUtility.HtmlDecode(await admin.GetStringAsync("/manage", Ct)).ShouldContain("/admin/step-review");
        WebUtility.HtmlDecode(await editor.GetStringAsync("/manage", Ct)).ShouldNotContain("/admin/step-review");

        var list = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/step-review", Ct));
        list.ShouldContain($"<a href=\"/manage/recipes/{first}/edit\">Review Pepper Steak</a>");
        list.ShouldContain("“Pepper Steak”, “Rice”");

        // Done takes one off.
        var done = await admin.PostFormAsync("/admin/step-review?handler=Done", ("id", first.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        done.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        (await admin.GetStringAsync("/admin/step-review", Ct)).ShouldNotContain($"/manage/recipes/{first}/edit");

        // Saving the recipe in the editor takes it off too (here with "##" added, as the page suggests).
        var saved = await editor.PostFormAsync($"/manage/recipes/{second}/edit",
            ("Input.Title", "Review Second Steak"), ("Input.Ingredients", "1 cup flour"),
            ("Input.Steps", "## Pepper Steak\nSear the beef.\nCover and cook.\n## Rice\nRinse rice\nCook 3 minutes."),
            ("Input.SourceType", "Manual"), ("Input.Version", "1"), ("Action", "publish"));
        saved.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        list = await admin.GetStringAsync("/admin/step-review", Ct);
        list.ShouldNotContain($"/manage/recipes/{second}/edit");
        list.ShouldContain($"/manage/recipes/{third}/edit");

        // Clear all ends the review.
        (await admin.PostFormAsync("/admin/step-review?handler=Clear")).StatusCode.ShouldBe(HttpStatusCode.Redirect);
        WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/step-review", Ct)).ShouldContain("Nothing left to review.");
        (await admin.GetStringAsync("/admin", Ct)).ShouldNotContain("may have a section name saved as a step");
    }

    [Fact]
    [Trait("Req", "AC-158")]
    public async Task The_review_runs_on_start_and_records_it()
    {
        using var admin = await factory.SignInAsync("review-admin-start@example.com", AppRoles.Admin);
        await admin.GetStringAsync("/admin", Ct); // the host has started

        var startup = factory.Services.GetServices<IHostedService>().OfType<BackgroundService>()
            .Single(h => h.GetType().Name == "StepReviewStartup");
        await startup.ExecuteTask!.WaitAsync(Ct);

        using var scope = factory.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<SettingsStore>().GetAsync(SettingKeys.StepReviewDone, Ct)).ShouldNotBeNull();
    }

    [Fact]
    [Trait("Req", "AC-70")]
    public async Task Editors_cannot_open_or_post_to_the_list()
    {
        using var editor = await factory.SignInAsync("review-editor-denied@example.com");

        (await editor.GetAsync("/admin/step-review", Ct)).StatusCode.ShouldNotBe(HttpStatusCode.OK);
        (await editor.PostFormAsync("/admin/step-review?handler=Clear")).StatusCode.ShouldNotBe(HttpStatusCode.Redirect);
    }

    [Fact]
    [Trait("Req", "SEC-30")]
    public async Task Posts_need_the_antiforgery_token()
    {
        using var admin = await factory.SignInAsync("review-admin-csrf@example.com", AppRoles.Admin);

        var response = await admin.PostAsync("/admin/step-review?handler=Clear", new FormUrlEncodedContent([]), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}

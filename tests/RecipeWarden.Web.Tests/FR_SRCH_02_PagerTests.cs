using System.Globalization;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using RecipeWarden.Core.Recipes;
using RecipeWarden.Core.Search;
using RecipeWarden.Infrastructure.Recipes;

namespace RecipeWarden.Web.Tests;

/// <summary>
/// FR-SRCH-02 pager (#69): <c>?page=N</c> on browse, search and tag pages shows that page. In Razor Pages "page" is
/// also a route value (the page's name), so the query value must be read from the query string, not bound by name.
/// </summary>
[Trait("Req", "FR-SRCH-02")]
public sealed class FR_SRCH_02_PagerTests(RecipeWardenFactory factory) : IClassFixture<RecipeWardenFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>One page and six more, titled so sort=title puts 01–24 on page 1 and 25–30 on page 2.</summary>
    private const int RecipeCount = SearchCriteria.PageSize + 6;

    private static string Title(int n) => "Pager Dish " + n.ToString("00", CultureInfo.InvariantCulture);

    private async Task SeedAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<RecipeService>();
        if ((await recipes.GetForReadingAsync("pager-dish-01", true, Ct)).Recipe is not null)
        {
            return;
        }

        for (var n = 1; n <= RecipeCount; n++)
        {
            var outcome = await recipes.CreateAsync(new RecipeEdit
            {
                Title = Title(n),
                IngredientsText = "1 cup flour",
                StepsText = "Mix.",
                Tags = ["pager"],
                WantsPublish = true,
            }, "seed", Ct);
            outcome.Id.ShouldBeGreaterThan(0);
        }
    }

    [Theory]
    [InlineData("/recipes?sort=title")]
    [InlineData("/search?q=pager&sort=title")]
    [InlineData("/tags/pager?sort=title")]
    public async Task Page_two_shows_the_next_recipes(string list)
    {
        await SeedAsync();
        using var reader = factory.CreateHttpsClient();

        var first = await reader.GetStringAsync(list, Ct);
        first.ShouldContain("Page 1 of 2");
        first.ShouldContain(Title(1));
        first.ShouldContain(Title(SearchCriteria.PageSize));
        first.ShouldNotContain(Title(SearchCriteria.PageSize + 1));

        var second = await reader.GetStringAsync(list + "&page=2", Ct);
        second.ShouldContain("Page 2 of 2");
        second.ShouldContain(Title(SearchCriteria.PageSize + 1));
        second.ShouldContain(Title(RecipeCount));
        second.ShouldNotContain(Title(1));
        second.ShouldContain("rel=\"prev\"");
        second.ShouldNotContain("rel=\"next\"");
    }

    [Fact]
    public async Task The_next_link_keeps_the_sort_and_leads_to_page_two()
    {
        await SeedAsync();
        using var reader = factory.CreateHttpsClient();

        var first = await reader.GetStringAsync("/recipes?sort=title", Ct);
        first.ShouldContain("href=\"/recipes?sort=title&amp;page=2\" rel=\"next\"");
    }

    [Theory]
    [InlineData("/recipes?page=99", "Page 2 of 2")]   // past the end: the last page
    [InlineData("/recipes?page=abc", "Page 1 of 2")]  // not a number: the first page
    [InlineData("/recipes?page=-3", "Page 1 of 2")]
    public async Task Out_of_range_pages_return_a_normal_page(string url, string pager)
    {
        await SeedAsync();
        using var reader = factory.CreateHttpsClient();

        var response = await reader.GetAsync(url, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.TextAsync()).ShouldContain(pager);
    }
}

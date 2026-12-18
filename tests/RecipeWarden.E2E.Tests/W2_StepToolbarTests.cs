using Microsoft.Playwright;
using RecipeWarden.Core.Security;

namespace RecipeWarden.E2E.Tests;

/// <summary>
/// W2, BR-138, BR-139, ADR 0065 (#72): the steps toolbar inserts and removes the same Markdown a person can type, and
/// the Preview tab shows the steps as the recipe page will, in a real browser.
/// </summary>
[Trait("Req", "FR-REC-02")]
[Trait("Req", "BR-138")]
public sealed class W2_StepToolbarTests(BrowserHost host) : IClassFixture<BrowserHost>
{
    [Fact]
    [Trait("Req", "AC-154")]
    public async Task Buttons_wrap_a_selection_insert_markers_at_the_cursor_and_take_them_off_again()
    {
        await host.CreateUserAsync("w2-toolbar@example.com", AppRoles.Editor);
        await using var context = await host.NewContextAsync();
        var page = await context.NewPageAsync();
        await BrowserHost.SignInAsync(page, "w2-toolbar@example.com");
        await page.GotoAsync("/manage/recipes/new");
        var steps = page.Locator("#Input_Steps");
        var toolbar = page.GetByRole(AriaRole.Toolbar, new() { Name = "Format steps" });

        // B with "gently" selected wraps it; a second click takes it off.
        await steps.FillAsync("Stir gently.");
        await Select(steps, 5, 11);
        await toolbar.GetByRole(AriaRole.Button, new() { Name = "Bold" }).ClickAsync();
        await Assertions.Expect(steps).ToHaveValueAsync("Stir **gently**.");
        await toolbar.GetByRole(AriaRole.Button, new() { Name = "Bold" }).ClickAsync();
        await Assertions.Expect(steps).ToHaveValueAsync("Stir gently.");

        // Nothing selected: I inserts a pair of "*" with the cursor between them, ready to type.
        await steps.FillAsync("Stir ");
        await Select(steps, 5, 5);
        await toolbar.GetByRole(AriaRole.Button, new() { Name = "Italic" }).ClickAsync();
        await page.Keyboard.TypeAsync("now");
        await Assertions.Expect(steps).ToHaveValueAsync("Stir *now*");

        // Ctrl+U underlines the selection.
        await Select(steps, 6, 9);
        await steps.PressAsync("Control+u");
        await Assertions.Expect(steps).ToHaveValueAsync("Stir *++now++*");

        // Section works on the line with the cursor; Step heading turns the line into "**…:**".
        await steps.FillAsync("Rice:\n1. Rinse\n   Rinse the rice.");
        await Select(steps, 2, 2);
        await toolbar.GetByRole(AriaRole.Button, new() { Name = "Section" }).ClickAsync();
        await Assertions.Expect(steps).ToHaveValueAsync("## Rice\n1. Rinse\n   Rinse the rice.");
        await Select(steps, 12, 12);
        await toolbar.GetByRole(AriaRole.Button, new() { Name = "Step heading" }).ClickAsync();
        await Assertions.Expect(steps).ToHaveValueAsync("## Rice\n1. **Rinse:**\n   Rinse the rice.");
        await toolbar.GetByRole(AriaRole.Button, new() { Name = "Step heading" }).ClickAsync();
        await Assertions.Expect(steps).ToHaveValueAsync("## Rice\n1. Rinse\n   Rinse the rice.");
    }

    [Fact]
    [Trait("Req", "AC-155")]
    [Trait("Req", "BR-139")]
    public async Task The_preview_tab_shows_sections_headings_and_emphasis()
    {
        await host.CreateUserAsync("w2-preview@example.com", AppRoles.Editor);
        await using var context = await host.NewContextAsync();
        var page = await context.NewPageAsync();
        await BrowserHost.SignInAsync(page, "w2-preview@example.com");
        await page.GotoAsync("/manage/recipes/new");

        await page.Locator("#Input_Steps").FillAsync("## Pepper Steak\n1. **Sear:**\n   Brown the **beef**.\n## Rice\n1. Rinse rice");
        await page.GetByRole(AriaRole.Tab, new() { Name = "Preview" }).ClickAsync();

        var preview = page.GetByRole(AriaRole.Tabpanel);
        await Assertions.Expect(preview.GetByRole(AriaRole.Heading, new() { Name = "Pepper Steak" })).ToBeVisibleAsync();
        await Assertions.Expect(preview.GetByRole(AriaRole.Heading, new() { Name = "Rice" })).ToBeVisibleAsync();
        await Assertions.Expect(preview.Locator(".step-title")).ToHaveTextAsync("Sear");
        await Assertions.Expect(preview.Locator("li strong:not(.step-title)")).ToHaveTextAsync("beef");
        await Assertions.Expect(page.Locator("#Input_Steps")).ToBeHiddenAsync();

        await page.GetByRole(AriaRole.Tab, new() { Name = "Edit" }).ClickAsync();
        await Assertions.Expect(page.Locator("#Input_Steps")).ToBeVisibleAsync();
    }

    private static async Task Select(ILocator textarea, int start, int end) =>
        await textarea.EvaluateAsync("(el, r) => { el.focus(); el.setSelectionRange(r[0], r[1]); }", new[] { start, end });
}

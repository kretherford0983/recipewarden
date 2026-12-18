using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RecipeWarden.Infrastructure.Audit;
using RecipeWarden.Infrastructure.Recipes;

namespace RecipeWarden.Web.Pages.Admin;

/// <summary>
/// BR-141, ADR 0066, AC-159 (#73): the recipes the one-time step review listed. Admin only (the /admin folder);
/// Done and Clear all post with antiforgery and are audited; nothing here changes a recipe.
/// </summary>
public sealed class StepReviewModel(StepReviewService review, AuditLog audit) : PageModel
{
    public IReadOnlyList<StepReviewItem> Items { get; private set; } = [];

    public string? Message { get; private set; }

    public async Task OnGetAsync(string? done)
    {
        Message = done switch
        {
            "one" => "Taken off the list.",
            "all" => "The list is cleared.",
            _ => null,
        };
        Items = await review.ListAsync(HttpContext.RequestAborted);
    }

    public async Task<IActionResult> OnPostDoneAsync(int id)
    {
        await review.DismissAsync(id, HttpContext.RequestAborted);
        await audit.RecordAsync("StepReview.Done", "Recipe", id.ToString(System.Globalization.CultureInfo.InvariantCulture), null, HttpContext.RequestAborted);
        return Redirect("/admin/step-review?done=one");
    }

    public async Task<IActionResult> OnPostClearAsync()
    {
        await review.ClearAsync(HttpContext.RequestAborted);
        await audit.RecordAsync("StepReview.Clear", null, null, null, HttpContext.RequestAborted);
        return Redirect("/admin/step-review?done=all");
    }
}

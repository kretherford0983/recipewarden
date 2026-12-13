using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RecipeWarden.Core.AiExchange;
using RecipeWarden.Core.Recipes;
using RecipeWarden.Core.Security;
using RecipeWarden.Infrastructure.AiExchange;
using RecipeWarden.Infrastructure.Import;
using RecipeWarden.Infrastructure.Recipes;
using RecipeWarden.Web.Security;

namespace RecipeWarden.Web.Pages.Manage.Import;

/// <summary>
/// FR-EXP-05, AC-27, AC-29, BR-92, BR-93, ADR 0033: paste or upload an AI reply, review it against the recipe, then save
/// it as a variant (default) or replace the original. Editor only (folder policy). The reply is read again on save.
/// </summary>
public sealed class AiResponseModel(AiExchangeService ai, Permissions permissions) : PageModel
{
    public const string BadFile = "Upload the reply as a .md or .txt file, or a recipe export .zip.";

    [BindProperty(SupportsGet = true, Name = "parent")]
    public string? Parent { get; set; }

    [BindProperty(Name = "reply")]
    public string? Reply { get; set; }

    /// <summary>FR-IMP-14: the batch folder of an uploaded zip's images (a random id; never a path).</summary>
    [BindProperty(Name = "zip")]
    public string? ZipId { get; set; }

    /// <summary>FR-IMP-14: what the zip kept for each block, to show and save its images.</summary>
    public IReadOnlyList<AiZipBlock>? ZipBlocks { get; private set; }

    public IReadOnlyList<AiReviewItem>? Items { get; private set; }
    public string? Error { get; private set; }

    public void OnGet() => Parent = SafeParent(Parent);

    private static string? SafeParent(string? slug) => SlugRules.IsValid(slug) ? slug : null;

    public async Task<IActionResult> OnPostReadAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        Parent = SafeParent(Parent);
        if (file is { Length: > 0 })
        {
            await using var stream = file.OpenReadStream();
            var (upload, error) = await UploadValidator.ReadDocumentAsync(stream, file.FileName, file.Length, cancellationToken);
            if (upload is null || upload.Kind is not (UploadKind.Markdown or UploadKind.Text or UploadKind.Zip))
            {
                Error = error ?? BadFile;
                return Page();
            }

            ZipId = null;
            if (upload.Kind == UploadKind.Zip)
            {
                var zipped = await ai.ReadZipAsync(upload, cancellationToken);
                if (zipped.Error is not null)
                {
                    Error = zipped.Error;
                    return Page();
                }

                Reply = zipped.Reply;
                ZipId = zipped.ZipId;
            }
            else
            {
                Reply = System.Text.Encoding.UTF8.GetString(upload.Bytes);
            }
        }

        if (string.IsNullOrWhiteSpace(Reply))
        {
            Error = "Paste the assistant's reply, or upload it as a file.";
            return Page();
        }

        if (Reply.Length > AiReplyReader.MaxReplyLength)
        {
            Error = "The reply is too long (512 KB at most).";
            return Page();
        }

        Items = await ai.ReviewAsync(Reply, Parent, cancellationToken);
        await LoadZipAsync(cancellationToken);
        if (Items.Count == 0)
        {
            Error = AiReplyReader.NoBlock;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync(int block, int version, string? mode, bool keepImages, CancellationToken cancellationToken)
    {
        Parent = SafeParent(Parent);
        var saveMode = mode == "replace" ? AiSaveMode.Replace : AiSaveMode.Variant;
        var publish = mode is "publish" or "replace";
        var saved = await ai.SaveAsync(Reply, block, Parent, saveMode, publish, version, Permissions.UserId(User),
            await permissions.IsAdminAsync(User), ZipId, keepImages, cancellationToken);
        var outcome = saved.Outcome;
        var image = saved.ImageWarning is null ? string.Empty : "image=zip";
        switch (outcome.Status)
        {
            case SaveStatus.Saved:
                return outcome.RecipeStatus == RecipeStatus.Published
                    ? Redirect("/recipes/" + outcome.Slug + (image.Length > 0 ? "?" + image : string.Empty))
                    : Redirect($"/manage/recipes/{outcome.Id}/edit?saved=draft" + (image.Length > 0 ? "&" + image : string.Empty));
            case SaveStatus.Conflict:
                Error = AiExchangeService.Changed;
                break;
            case SaveStatus.Invalid:
                Error = string.Join(" ", outcome.Errors.Concat(outcome.PublishProblems).Select(p => p.Message));
                break;
            default:
                Error = "That part of the reply cannot be saved. Review it again.";
                break;
        }

        Items = await ai.ReviewAsync(Reply, Parent, cancellationToken);
        await LoadZipAsync(cancellationToken);
        return Page();
    }

    /// <summary>FR-IMP-14: an image the uploaded zip kept for a block, for Editors only (the /Manage folder).</summary>
    public async Task<IActionResult> OnGetZipImageAsync(string? zip, int block, int n, CancellationToken cancellationToken) =>
        await ai.ZipImagePathAsync(zip, block, n, cancellationToken) is { } path ? PhysicalFile(path, "image/webp") : NotFound();

    private async Task LoadZipAsync(CancellationToken cancellationToken)
    {
        ZipBlocks = await ai.ZipBlocksAsync(ZipId, cancellationToken);
        if (ZipBlocks is null)
        {
            ZipId = null;
        }
    }
}

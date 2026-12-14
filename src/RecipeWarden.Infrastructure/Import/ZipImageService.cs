using RecipeWarden.Core.Import;
using RecipeWarden.Core.Recipes;
using RecipeWarden.Infrastructure.Media;
using RecipeWarden.Infrastructure.Recipes;

namespace RecipeWarden.Infrastructure.Import;

/// <summary>
/// FR-IMP-14, BR-137, SEC-52, ADR 0063: the images of a recipe .zip. On import, each image a recipe-md file names is
/// found in the zip, checked, re-encoded and kept in the import's batch folder as <c>zip-&lt;n&gt;.webp</c> (30 days,
/// FR-IMP-08); what cannot be used becomes a review warning. On save, the kept images become the recipe's finish and
/// step images. Shared by file import and Import AI response.
/// </summary>
public sealed class ZipImageService(ImageStore images, RecipeService recipes)
{
    /// <summary>The manifest an Import AI response zip leaves in its batch folder (it has no import job).</summary>
    public const string ManifestName = "blocks.json";

    /// <summary>When a batch folder's manifest says it was made; null when it has none or it cannot be read.</summary>
    public static DateTimeOffset? ManifestCreatedAt(string folder)
    {
        var path = Path.Combine(folder, ManifestName);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.TryGetProperty("CreatedAt", out var created) && created.TryGetDateTimeOffset(out var at) ? at : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Keeps the images <paramref name="recipe"/> names (relative to <paramref name="documentPath"/>) in
    /// <paramref name="folder"/>, numbering them from <paramref name="next"/>. The result has <see cref="ImportedRecipe.ZipImages"/>
    /// set, <see cref="ImportedRecipe.ImageRefs"/> cleared, and a remark for every image left out.
    /// </summary>
    public static async Task<ImportedRecipe> KeepAsync(RecipeZip zip, string documentPath, ImportedRecipe recipe, string folder,
        Func<int> next, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zip);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(next);
        if (recipe.ImageRefs is not { } refs)
        {
            return recipe;
        }

        var remarks = recipe.Remarks.ToList();
        async Task<string?> KeepOne(string reference)
        {
            if (RecipeZipRules.ResolveImage(documentPath, reference) is not { } entry)
            {
                remarks.Add(RecipeZipRules.UnusableImage(reference));
                return null;
            }

            var (bytes, warning) = zip.ReadImage(entry);
            if (bytes is null)
            {
                remarks.Add(warning!);
                return null;
            }

            var (encoded, error) = ImageEncoder.Encode(bytes);
            if (encoded is null)
            {
                remarks.Add(RecipeZipRules.RefusedImage(entry, error!));
                return null;
            }

            var name = RecipeZipRules.StoredName(next());
            Directory.CreateDirectory(folder);
            await File.WriteAllBytesAsync(Path.Combine(folder, name), encoded.Full, cancellationToken).ConfigureAwait(false);
            return name;
        }

        var finish = refs.Finish is null ? null : await KeepOne(refs.Finish).ConfigureAwait(false);
        var steps = new List<StepImageRef>();
        foreach (var step in refs.Steps)
        {
            if (await KeepOne(step.Path).ConfigureAwait(false) is { } kept)
            {
                steps.Add(step with { Path = kept });
            }
        }

        return recipe with
        {
            ImageRefs = null,
            ZipImages = finish is null && steps.Count == 0 ? null : new RecipeImageRefs(finish, steps),
            Remarks = remarks,
        };
    }

    /// <summary>
    /// Saves the kept images on recipe <paramref name="recipeId"/>: the finish image, then each step image on the step
    /// it belongs to (<see cref="RecipeZipRules.PlaceStepImages"/>; <paramref name="stepsWhenRead"/> is how many steps
    /// the recipe had when imported). Returns a warning when some could not be saved or placed, else null.
    /// </summary>
    public async Task<string?> ApplyAsync(int recipeId, RecipeImageRefs kept, string folder, int stepsWhenRead, string userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(kept);
        var failed = 0;
        async Task<string?> Store(string name)
        {
            var path = Path.Combine(folder, name);
            if (!RecipeZipRules.IsStoredName(name) || !File.Exists(path))
            {
                failed++;
                return null;
            }

            var (id, _) = await images.SaveAsync(await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false), null, userId, cancellationToken)
                .ConfigureAwait(false);
            if (id is null)
            {
                failed++;
            }

            return id;
        }

        if (kept.Finish is { } finish && await Store(finish).ConfigureAwait(false) is { } finishId)
        {
            await recipes.SetFinishImageAsync(recipeId, finishId, userId, cancellationToken).ConfigureAwait(false);
        }

        var unplaced = 0;
        if (kept.Steps.Count > 0 && await recipes.GetForEditAsync(recipeId, cancellationToken).ConfigureAwait(false) is { } saved)
        {
            var texts = saved.StepPhotos.Select(s => s.Text).ToList();
            (var placed, unplaced) = RecipeZipRules.PlaceStepImages(kept.Steps, texts, stepsWhenRead);
            foreach (var (index, name) in placed)
            {
                if (await Store(name).ConfigureAwait(false) is { } stepId)
                {
                    await recipes.SetStepImageAsync(recipeId, index, stepId, userId, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        var warnings = new List<string>();
        if (unplaced > 0)
        {
            warnings.Add(RecipeZipRules.StepImagesLeftOut(unplaced));
        }

        if (failed > 0)
        {
            warnings.Add(RecipeZipRules.ImagesNotKept);
        }

        return warnings.Count == 0 ? null : string.Join(". ", warnings);
    }

    /// <summary>How many steps the imported text has (for <see cref="ApplyAsync"/>).</summary>
    public static int StepCount(string? steps) => StepTextRules.Split(steps).Count;
}

using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RecipeWarden.Core.Recipes;
using RecipeWarden.Infrastructure.Data;
using RecipeWarden.Infrastructure.Settings;

namespace RecipeWarden.Infrastructure.Recipes;

/// <summary>A recipe the one-time review listed, with the steps that look like section names (BR-141).</summary>
public sealed record StepReviewItem(int RecipeId, string Title, bool InTrash, IReadOnlyList<string> Names);

/// <summary>
/// BR-141, ADR 0066 (#73): the one-time review after upgrading to 1.1.1. On the first start it reads every recipe
/// (trash included), stores the ones whose steps look like a section name saved as a step, and records that it ran,
/// so it never runs again (a fresh install has no recipes, so it just records that). It never changes a recipe:
/// an Admin opens each one, and Done, saving the recipe or Clear all takes it off the list.
/// </summary>
public sealed class StepReviewService(AppDbContext db, SettingsStore settings, TimeProvider clock)
{
    private sealed record Flag(int Id, string[] Names);

    /// <summary>Runs the review if it has not run yet; true when it ran now.</summary>
    public async Task<bool> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        if (await settings.GetAsync(SettingKeys.StepReviewDone, cancellationToken).ConfigureAwait(false) is not null)
        {
            return false;
        }

        var steps = await db.Steps.AsNoTracking().IgnoreQueryFilters() // the trash too
            .OrderBy(s => s.RecipeId).ThenBy(s => s.SortOrder)
            .Select(s => new { s.RecipeId, s.SectionName, s.Title, s.Text, HasImage = s.ImageId != null })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var flags = steps.GroupBy(s => s.RecipeId)
            .Select(g => new Flag(g.Key, StepReviewRules.SectionNames(g.Select(s => new ReviewStep(s.SectionName, s.Title, s.Text, s.HasImage)).ToList()).ToArray()))
            .Where(f => f.Names.Length > 0)
            .ToList();

        await WriteAsync(flags, cancellationToken).ConfigureAwait(false);
        await settings.SetAsync(SettingKeys.StepReviewDone, clock.GetUtcNow().ToString("O", CultureInfo.InvariantCulture), cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <summary>How many recipes are still listed (0 when the review hasn't run or is finished).</summary>
    public async Task<int> CountAsync(CancellationToken cancellationToken = default) =>
        (await ListAsync(cancellationToken).ConfigureAwait(false)).Count;

    /// <summary>The listed recipes that still exist, in title order.</summary>
    public async Task<IReadOnlyList<StepReviewItem>> ListAsync(CancellationToken cancellationToken = default)
    {
        var flags = await ReadAsync(cancellationToken).ConfigureAwait(false);
        if (flags.Count == 0)
        {
            return [];
        }

        var ids = flags.Select(f => f.Id).ToList();
        var recipes = await db.Recipes.AsNoTracking().IgnoreQueryFilters().Where(r => ids.Contains(r.Id))
            .Select(r => new { r.Id, r.Title, r.DeletedAt })
            .ToDictionaryAsync(r => r.Id, cancellationToken).ConfigureAwait(false);
        return flags.Where(f => recipes.ContainsKey(f.Id))
            .Select(f => new StepReviewItem(f.Id, recipes[f.Id].Title, recipes[f.Id].DeletedAt is not null, f.Names))
            .OrderBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Takes one recipe off the list (Done, or the recipe was saved).</summary>
    public async Task DismissAsync(int recipeId, CancellationToken cancellationToken = default)
    {
        var flags = await ReadAsync(cancellationToken).ConfigureAwait(false);
        if (flags.RemoveAll(f => f.Id == recipeId) > 0)
        {
            await WriteAsync(flags, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Ends the review: the list is emptied; it does not run again.</summary>
    public Task ClearAsync(CancellationToken cancellationToken = default) => WriteAsync([], cancellationToken);

    private async Task<List<Flag>> ReadAsync(CancellationToken cancellationToken)
    {
        var json = await settings.GetAsync(SettingKeys.StepReviewFlags, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<Flag>>(json) ?? [];
        }
        catch (JsonException)
        {
            return []; // a damaged value only loses the list; recipes are untouched
        }
    }

    private Task WriteAsync(List<Flag> flags, CancellationToken cancellationToken) =>
        settings.SetAsync(SettingKeys.StepReviewFlags, flags.Count == 0 ? null : JsonSerializer.Serialize(flags), cancellationToken);
}

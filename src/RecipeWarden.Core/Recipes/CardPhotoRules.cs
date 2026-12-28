using RecipeWarden.Core.AiParser;

namespace RecipeWarden.Core.Recipes;

/// <summary>
/// BR-145, ADR 0058 D7 (#79): a recipe's card photos (the original card or page) can be added, reordered and removed on
/// the recipe editor, on any recipe, up to the photo import limit.
/// </summary>
public static class CardPhotoRules
{
    public const int MaxCardPhotos = PhotoImportRules.MaxPhotos;

    public const string TooMany = "A recipe can have at most 4 card photos. Remove one to add another.";

    /// <summary>Why another card photo cannot be added to a recipe that has <paramref name="existing"/>, or null.</summary>
    public static string? CheckAdd(int existing) => existing < MaxCardPhotos ? null : TooMany;

    /// <summary>
    /// The order after moving the item at <paramref name="index"/> one place up (<paramref name="delta"/> −1) or down
    /// (+1), or null when it cannot move that way. The input is not changed.
    /// </summary>
    public static IReadOnlyList<T>? Move<T>(IReadOnlyList<T> items, int index, int delta)
    {
        ArgumentNullException.ThrowIfNull(items);
        var target = index + delta;
        if (delta is not (-1 or 1) || index < 0 || index >= items.Count || target < 0 || target >= items.Count)
        {
            return null;
        }

        var moved = items.ToList();
        (moved[index], moved[target]) = (moved[target], moved[index]);
        return moved;
    }
}

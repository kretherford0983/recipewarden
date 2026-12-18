namespace RecipeWarden.Core.Recipes;

/// <summary>A saved step as the one-time review sees it (BR-141).</summary>
public sealed record ReviewStep(string? SectionName, string? Title, string Text, bool HasImage = false);

/// <summary>
/// BR-141, ADR 0066 (#73): before 1.1.1 a section name typed without a colon ("Pepper Steak", "Rice") was saved as a
/// step of its own. After the upgrade such recipes are listed once for an Admin to check; nothing is changed here.
/// A step looks like a section name when it has no heading and no photo, is one to four words of Title Case with no
/// digits and no ending punctuation, and more steps follow it in the same section. "Rinse rice" (lower-case second
/// word) and "Gather all ingredients." are steps; a single capitalised word such as "Serve" between steps is listed
/// too, which is why a person decides.
/// </summary>
public static class StepReviewRules
{
    public const int MaxWords = 4;
    public const int MaxLength = 40;

    private static readonly HashSet<string> MinorWords = new(StringComparer.Ordinal)
    {
        "a", "an", "and", "as", "at", "for", "in", "of", "on", "or", "the", "to", "with", "&", "+", "-", "–",
    };

    /// <summary>The plain names of the steps that look like section names, in order.</summary>
    public static IReadOnlyList<string> SectionNames(IReadOnlyList<ReviewStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var names = new List<string>();
        for (var i = 0; i < steps.Count - 1; i++)
        {
            var step = steps[i];
            if (step.Title is not null || step.HasImage
                || !string.Equals(steps[i + 1].SectionName, step.SectionName, StringComparison.Ordinal))
            {
                continue;
            }

            var name = StepFormat.Plain(step.Text).Trim();
            if (LooksLikeName(name))
            {
                names.Add(name);
            }
        }

        return names;
    }

    /// <summary>One to four Title Case words, no digits, no ending punctuation, no brackets.</summary>
    public static bool LooksLikeName(string? text)
    {
        var name = (text ?? string.Empty).Trim();
        if (name.Length == 0 || name.Length > MaxLength || name.Any(char.IsDigit) || name.IndexOfAny(['(', ')', '[', ']']) >= 0
            || char.IsPunctuation(name[^1]) || !char.IsUpper(name[0]))
        {
            return false;
        }

        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length <= MaxWords && words.All(w => MinorWords.Contains(w) || char.IsUpper(w[0]));
    }
}

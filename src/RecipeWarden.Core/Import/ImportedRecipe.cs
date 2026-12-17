using RecipeWarden.Core.Recipes;

namespace RecipeWarden.Core.Import;

/// <summary>Where an import came from (8.5 ImportJob.SourceKind; ADR 0024 adds Paste and Text).</summary>
public enum ImportSourceKind
{
    Url,
    Paste,
    Markdown,
    Text,
    Docx,
    Pdf,

    /// <summary>FR-IMP-13: photos read by the AI parser (ADR 0058).</summary>
    Photo,

    /// <summary>FR-IMP-14: a recipe-md file read from an export .zip, with its images (ADR 0063).</summary>
    Zip,
}

/// <summary>How the recipe was found in the source (FR-IMP-01 order, then the file importers).</summary>
public enum ExtractionMethod
{
    JsonLd,
    Microdata,
    Heuristic,
    RecipeMarkdown,
    Headings,

    /// <summary>FR-IMP-12, BR-117: recipe-scrapers' site-specific reader (M10, ADR 0059).</summary>
    SiteReader,
}

/// <summary>
/// A recipe read from a page or file, as the text the editor form takes (ADR 0025): the review page fills the
/// editor with these fields, and the normal save pipeline parses and validates them. Everything here is plain text
/// (BR-13); nothing is ever rendered as HTML.
/// </summary>
public sealed record ImportedRecipe
{
    public string? Title { get; init; }
    public string? Description { get; init; }

    /// <summary>"4", "6-8" (ADR 0010).</summary>
    public string? Servings { get; init; }

    /// <summary>Minutes or "20-25" (ADR 0010).</summary>
    public string? PrepTime { get; init; }
    public string? CookTime { get; init; }
    public string? TotalTime { get; init; }

    /// <summary>A finished amount, e.g. "12 fl oz" (ADR 0019); only set when it reads as an amount.</summary>
    public string? Yield { get; init; }

    public bool IsPrecision { get; init; }
    public string? Pan { get; init; }
    public string? FinishedDensity { get; init; }

    /// <summary>One ingredient per line; "Name:" lines start a group.</summary>
    public string? Ingredients { get; init; }

    /// <summary>Steps in the editor's format (<see cref="StepTextRules.Join"/>).</summary>
    public string? Steps { get; init; }

    public string? Notes { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = [];

    public SourceType? SourceType { get; init; }
    public string? SourceName { get; init; }
    public string? SourceUrl { get; init; }
    public string? SourceAuthor { get; init; }

    /// <summary>The finish image's address on the source site, offered for copying (FR-IMP-02, BR-12).</summary>
    public string? ImageUrl { get; init; }

    public ExtractionMethod Method { get; init; }

    /// <summary>recipe-md's <c>slug:</c>, used to match an AI reply to its recipe (ADR 0033).</summary>
    public string? Slug { get; init; }

    /// <summary>ADR 0035: the page's or file's nutrition per serving, kept as the recipe's imported panel.</summary>
    public Nutrition.NutrientValues? Nutrition { get; init; }

    /// <summary>recipe-md's "## Changes" section (BR-95); it is also added to <see cref="Notes"/>.</summary>
    public string? Changes { get; init; }

    /// <summary>BR-125: other batch sizes of this recipe from the same file, folded into <see cref="Notes"/>.</summary>
    public IReadOnlyList<FoldedBatch> FoldedBatches { get; init; } = [];

    /// <summary>
    /// FR-IMP-14, BR-137: the finish and step images a recipe-md file names (<c>image:</c> and <c>![…](path)</c> under a
    /// step), as written in the file. Only a zip import can resolve them.
    /// </summary>
    public RecipeImageRefs? ImageRefs { get; init; }

    /// <summary>
    /// FR-IMP-14, ADR 0063: the images found in the zip, re-encoded (SEC-52) into the import's batch folder; each path
    /// is a file name there (<c>zip-3.webp</c>). Saved with the recipe when the box is ticked.
    /// </summary>
    public RecipeImageRefs? ZipImages { get; init; }

    /// <summary>Notes about the extraction itself, e.g. a yield that could not be used.</summary>
    public IReadOnlyList<string> Remarks { get; init; } = [];

    /// <summary>Whether anything recipe-like was found (a title alone is not enough).</summary>
    public bool HasContent => !string.IsNullOrWhiteSpace(Ingredients) || !string.IsNullOrWhiteSpace(Steps);
}

/// <summary>A step's image: the step's 0-based position and its text when read (to find it again after edits).</summary>
public sealed record StepImageRef(int Index, string StepText, string Path);

/// <summary>FR-IMP-14: a recipe's finish image and step images, as paths.</summary>
public sealed record RecipeImageRefs(string? Finish, IReadOnlyList<StepImageRef> Steps)
{
    public bool IsEmpty => Finish is null && Steps.Count == 0;

    /// <summary>Every path, finish first, then the steps in order.</summary>
    public IReadOnlyList<string> All => (Finish is null ? Steps.Select(s => s.Path) : Steps.Select(s => s.Path).Prepend(Finish)).ToList();
}

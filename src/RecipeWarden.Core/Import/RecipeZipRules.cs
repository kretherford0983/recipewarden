using System.Globalization;
using RecipeWarden.Core.Backup;

namespace RecipeWarden.Core.Import;

/// <summary>One entry of a zip's central directory, as the reader reports it (sizes are as declared).</summary>
public sealed record ZipEntryInfo(string Name, long Length, bool IsEncrypted);

/// <summary>
/// FR-IMP-14, BR-137, SEC-50, SEC-51, SEC-54, ADR 0063: what a recipe .zip may hold and how its parts are found. The
/// layout is what the exporter writes (FR-EXP-02/03): <c>&lt;slug&gt;.md</c> with <c>images/…</c> beside it, or one
/// folder per recipe. Every check here works on names and declared sizes; the reader enforces the sizes again while
/// it reads, because a zip can lie about them.
/// </summary>
public static class RecipeZipRules
{
    public const long MaxZipBytes = Security.UploadRules.MaxZipBytes;
    public const long MaxUnpackedBytes = 200L * 1024 * 1024;
    public const int MaxEntries = 2000;

    /// <summary>Owner decision (2026-12-13): each recipe is its own review page, so a zip holds at most 25.</summary>
    public const int MaxRecipes = 25;

    /// <summary>Recipe files are read at most this many folders deep (a bulk export uses one).</summary>
    public const int MaxFolderDepth = 2;

    public const string TooBig = "Recipe .zip files must be 50 MB or smaller";
    public const string TooManyEntries = "The .zip holds more than 2,000 files, so it is not accepted";
    public const string TooBigUnpacked = "The .zip unpacks to more than 200 MB, so it is not accepted";
    public const string Encrypted = "Password-protected .zip files are not accepted";
    public const string Damaged = "The .zip is damaged";
    public const string NoDocuments = "The .zip holds no recipe files (.md or .txt)";
    public const string TooManyRecipes = "The .zip holds more than 25 recipes. Split the export into collections of 25 recipes or fewer";

    /// <summary>BR-137 review warning: the file names an image the zip does not have.</summary>
    public static string MissingImage(string path) => $"{path} is not in the zip, so it was not imported";

    /// <summary>BR-137 review warning: the image is there but was refused (type, size, unreadable).</summary>
    public static string RefusedImage(string path, string reason) => $"{path} was not imported: {reason}";

    /// <summary>BR-137 review warning: the path points outside the zip or is a web address.</summary>
    public static string UnusableImage(string path) => $"{path} is not a path inside the zip, so it was not imported";

    /// <summary>A plain .md file names images that only its export .zip carries.</summary>
    public const string ImagesNeedZip = "This file names images (finish or step photos). Import the export's .zip to bring them with it";

    public static string Unsafe(string reason) => "The .zip is not accepted: " + reason;

    /// <summary>
    /// SEC-51, SEC-54: null when the central directory is acceptable — at most <see cref="MaxEntries"/> entries,
    /// <see cref="MaxUnpackedBytes"/> declared in all, no encrypted entry, every name a safe relative path.
    /// </summary>
    public static string? CheckEntries(IReadOnlyCollection<ZipEntryInfo> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count > MaxEntries)
        {
            return TooManyEntries;
        }

        long total = 0;
        foreach (var entry in entries)
        {
            if (ArchiveRules.CheckSafePath(entry.Name) is { } reason)
            {
                return Unsafe(reason);
            }

            if (entry.IsEncrypted)
            {
                return Encrypted;
            }

            if (entry.Length < 0)
            {
                return Damaged;
            }

            total += entry.Length;
            if (total > MaxUnpackedBytes)
            {
                return TooBigUnpacked;
            }
        }

        return null;
    }

    /// <summary>
    /// A recipe document: a .md, .markdown or .txt file at most <see cref="MaxFolderDepth"/> folders deep, not inside a
    /// hidden folder or macOS's <c>__MACOSX/</c> resource folder, and not itself hidden.
    /// </summary>
    public static bool IsDocument(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.EndsWith('/'))
        {
            return false;
        }

        var segments = name.Split('/');
        if (segments.Length - 1 > MaxFolderDepth || segments.Any(s => s.StartsWith('.') || s.Equals("__MACOSX", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var ext = Path.GetExtension(name).ToLowerInvariant();
        return ext is ".md" or ".markdown" or ".txt";
    }

    /// <summary>
    /// BR-137: the zip entry an image reference in <paramref name="documentPath"/> points to, relative to that file's
    /// folder ("images/finish.webp" beside "soup/soup.md" is "soup/images/finish.webp"). Null for a web address, an
    /// absolute path, a query or fragment, or a path that climbs above the zip's root.
    /// </summary>
    public static string? ResolveImage(string documentPath, string? reference)
    {
        ArgumentNullException.ThrowIfNull(documentPath);
        var r = (reference ?? string.Empty).Trim();
        if (r.Contains('%', StringComparison.Ordinal))
        {
            try
            {
                r = Uri.UnescapeDataString(r);
            }
            catch (UriFormatException)
            {
                return null;
            }
        }

        if (r.Length == 0 || r.StartsWith('/') || r.IndexOfAny([':', '\\', '?', '#']) >= 0 || r.Any(char.IsControl))
        {
            return null;
        }

        var parts = documentPath.Split('/').SkipLast(1).ToList();
        foreach (var segment in r.Split('/'))
        {
            switch (segment)
            {
                case "" or ".":
                    continue;
                case "..":
                    if (parts.Count == 0)
                    {
                        return null;
                    }

                    parts.RemoveAt(parts.Count - 1);
                    continue;
                default:
                    parts.Add(segment);
                    continue;
            }
        }

        var path = string.Join('/', parts);
        return path.Length > 0 && ArchiveRules.CheckSafePath(path) is null ? path : null;
    }

    /// <summary>The batch-folder file name of the <paramref name="n"/>th image kept from a zip (ADR 0063).</summary>
    public static string StoredName(int n) => "zip-" + n.ToString(CultureInfo.InvariantCulture) + ".webp";

    /// <summary>True for a name <see cref="StoredName"/> makes; anything else is never opened from the batch folder.</summary>
    public static bool IsStoredName(string? name) =>
        name is { Length: > 9 and <= 14 } && name.StartsWith("zip-", StringComparison.Ordinal) && name.EndsWith(".webp", StringComparison.Ordinal)
        && name[4..^5].All(char.IsAsciiDigit);

    /// <summary>
    /// Where each kept step image goes in the saved recipe: first the step with the same text (each step used once),
    /// then — when the number of steps did not change — the same position. Images whose step cannot be found are left
    /// out and counted.
    /// </summary>
    public static (IReadOnlyList<(int StepIndex, string Path)> Placed, int Unplaced) PlaceStepImages(
        IReadOnlyList<StepImageRef> images, IReadOnlyList<string> savedSteps, int stepsWhenRead)
    {
        ArgumentNullException.ThrowIfNull(images);
        ArgumentNullException.ThrowIfNull(savedSteps);
        var used = new HashSet<int>();
        var placed = new List<(int, string)>();
        var unplaced = 0;
        foreach (var image in images)
        {
            var key = Normalize(image.StepText);
            var match = Enumerable.Range(0, savedSteps.Count).Where(i => !used.Contains(i) && Normalize(savedSteps[i]) == key)
                .Select(i => (int?)i).FirstOrDefault();
            if (match is null && savedSteps.Count == stepsWhenRead && image.Index < savedSteps.Count && !used.Contains(image.Index))
            {
                match = image.Index;
            }

            if (match is { } index)
            {
                used.Add(index);
                placed.Add((index, image.Path));
            }
            else
            {
                unplaced++;
            }
        }

        return (placed, unplaced);
    }

    /// <summary>The save warning when a kept image is gone (older than 30 days) or could not be stored.</summary>
    public const string ImagesNotKept = "Some images from the zip could not be saved; add them on the recipe's edit page";

    /// <summary>The notice after saving when some of the zip's images were left out (either reason above).</summary>
    public const string ImagesNotPlaced = "The recipe was saved, but some images from the zip could not be saved or matched to their steps. Add them on the edit page.";

    /// <summary>The save warning when some step images had no step to go to.</summary>
    public static string StepImagesLeftOut(int count) => count == 1
        ? "One step image from the zip was left out because its step was changed or removed"
        : $"{count.ToString(CultureInfo.InvariantCulture)} step images from the zip were left out because their steps were changed or removed";

    private static string Normalize(string? text) => string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

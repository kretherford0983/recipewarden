using System.IO.Compression;
using RecipeWarden.Core.Import;
using RecipeWarden.Core.Security;

namespace RecipeWarden.Infrastructure.Import;

/// <summary>A recipe file read from a zip (FR-IMP-14): its entry path, kind and bytes (UTF-8 text, checked).</summary>
public sealed record ZipDocument(string Path, UploadKind Kind, byte[] Bytes);

/// <summary>A recipe file in the zip that could not be read, and why.</summary>
public sealed record ZipDocumentProblem(string Path, string Error);

/// <summary>
/// FR-IMP-14, SEC-51, SEC-54, ADR 0063: reads a recipe .zip that <see cref="UploadValidator"/> has already accepted,
/// in memory. Nothing is extracted to disk. Every read counts the real bytes (a zip's declared sizes can lie): a recipe
/// file at most 20 MB, an image at most 10 MB, and at most 200 MB for the whole zip; past the total, nothing more is
/// read.
/// </summary>
public sealed class RecipeZip : IDisposable
{
    private readonly ZipArchive archive;
    private readonly Dictionary<string, ZipArchiveEntry> entries;
    private long unpacked;

    private RecipeZip(ZipArchive archive)
    {
        this.archive = archive;
        entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        foreach (var e in archive.Entries)
        {
            entries.TryAdd(e.FullName, e);
        }
    }

    /// <summary>Opens validated zip bytes; null with the reason when the zip is damaged.</summary>
    public static (RecipeZip? Zip, string? Error) Open(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (UploadValidator.CheckZip(bytes) is { } error)
        {
            return (null, error);
        }

        return (new RecipeZip(new ZipArchive(new MemoryStream(bytes, writable: false), ZipArchiveMode.Read)), null);
    }

    /// <summary>
    /// The recipe files (<see cref="RecipeZipRules.IsDocument"/>) in name order, each read and checked as text, and
    /// those that could not be read.
    /// </summary>
    public (IReadOnlyList<ZipDocument> Documents, IReadOnlyList<ZipDocumentProblem> Problems) ReadDocuments()
    {
        var documents = new List<ZipDocument>();
        var problems = new List<ZipDocumentProblem>();
        foreach (var (path, entry) in entries.Where(e => RecipeZipRules.IsDocument(e.Key)).OrderBy(e => e.Key, StringComparer.Ordinal))
        {
            var (bytes, error) = Read(entry, UploadRules.MaxDocumentBytes, UploadRules.DocumentTooBig);
            if (bytes is null)
            {
                problems.Add(new ZipDocumentProblem(path, error!));
                if (error == RecipeZipRules.TooBigUnpacked)
                {
                    break;
                }

                continue;
            }

            if (!UploadRules.IsText(bytes))
            {
                problems.Add(new ZipDocumentProblem(path, UploadRules.NotText));
                continue;
            }

            var kind = path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ? UploadKind.Text : UploadKind.Markdown;
            documents.Add(new ZipDocument(path, kind, bytes));
        }

        return (documents, problems);
    }

    /// <summary>
    /// The image at <paramref name="path"/> (an entry name from <see cref="RecipeZipRules.ResolveImage"/>), checked as
    /// an image upload (SEC-50: JPEG, PNG or WebP by extension and magic bytes; 10 MB), or the BR-137 warning.
    /// </summary>
    public (byte[]? Bytes, string? Warning) ReadImage(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!entries.TryGetValue(path, out var entry) || path.EndsWith('/'))
        {
            return (null, RecipeZipRules.MissingImage(path));
        }

        var (bytes, error) = Read(entry, UploadRules.MaxImageBytes, UploadRules.ImageTooBig);
        if (bytes is null)
        {
            return (null, RecipeZipRules.RefusedImage(path, error!));
        }

        var check = UploadRules.CheckImage(path, bytes.LongLength, bytes.AsSpan(0, Math.Min(bytes.Length, UploadRules.HeadLength)));
        return check.IsAllowed ? (bytes, null) : (null, RecipeZipRules.RefusedImage(path, check.Error!));
    }

    public void Dispose() => archive.Dispose();

    private (byte[]? Bytes, string? Error) Read(ZipArchiveEntry entry, long max, string tooBig)
    {
        try
        {
            using var stream = entry.Open();
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
            {
                unpacked += read;
                if (unpacked > RecipeZipRules.MaxUnpackedBytes)
                {
                    return (null, RecipeZipRules.TooBigUnpacked);
                }

                if (buffer.Length + read > max)
                {
                    return (null, tooBig);
                }

                buffer.Write(chunk, 0, read);
            }

            return (buffer.ToArray(), null);
        }
        catch (InvalidDataException)
        {
            return (null, RecipeZipRules.Damaged);
        }
    }
}

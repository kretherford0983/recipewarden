using System.Text;
using System.Text.RegularExpressions;

namespace RecipeWarden.Core.Recipes;

/// <summary>A piece of step text with the emphasis that applies to it (BR-139).</summary>
public sealed record TextRun(string Text, bool Bold = false, bool Italic = false, bool Underline = false)
{
    public bool IsPlain => !Bold && !Italic && !Underline;
}

/// <summary>
/// BR-139, ADR 0065: step text may carry three kinds of emphasis, written as Markdown-style markers in the plain text:
/// <c>**bold**</c> (or <c>__bold__</c>), <c>*italic*</c> and <c>++underline++</c>. A marker counts only when it has a
/// partner and the text inside neither starts nor ends with a space ("2 * 3 * 4" and "C++ code" stay as typed). Markers
/// are never turned into HTML here: pages build the tags themselves around encoded text (SEC-22). Everything that
/// reads step text for meaning (search, timers, temperatures, JSON-LD, step-photo matching) uses <see cref="Plain"/>.
/// </summary>
public static partial class StepFormat
{
    private static readonly string[] Markers = ["**", "++", "*"];

    [GeneratedRegex(@"__(?=\S)(?<t>[^_\n]+?)(?<=\S)__", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex UnderscoreBold();

    /// <summary>The text split into runs, in order; adjacent runs with the same emphasis are merged.</summary>
    public static IReadOnlyList<TextRun> Runs(string? text)
    {
        var runs = new List<TextRun>();
        if (string.IsNullOrEmpty(text))
        {
            return runs;
        }

        Read(Normalize(text), false, false, false, runs, 0);
        return Merge(runs);
    }

    /// <summary>The text without emphasis markers ("Stir **gently**" → "Stir gently").</summary>
    public static string Plain(string? text) => string.Concat(Runs(text).Select(r => r.Text));

    /// <summary>True when the text holds at least one emphasis marker that is read as emphasis.</summary>
    public static bool HasEmphasis(string? text) => Runs(text).Any(r => !r.IsPlain);

    /// <summary>"__bold__" is written as "**bold**", so stored text uses one bold marker.</summary>
    public static string Normalize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!text.Contains("__", StringComparison.Ordinal))
        {
            return text;
        }

        try
        {
            return UnderscoreBold().Replace(text, "**${t}**");
        }
        catch (RegexMatchTimeoutException)
        {
            return text;
        }
    }

    private static void Read(string text, bool bold, bool italic, bool underline, List<TextRun> runs, int depth)
    {
        var plain = new StringBuilder();
        var at = 0;
        while (at < text.Length)
        {
            var opened = depth < 6 ? Open(text, at) : null;
            if (opened is not { } found)
            {
                plain.Append(text[at]);
                at++;
                continue;
            }

            if (plain.Length > 0)
            {
                runs.Add(new TextRun(plain.ToString(), bold, italic, underline));
                plain.Clear();
            }

            var inner = text[(at + found.Marker.Length)..found.Close];
            Read(
                inner,
                bold || found.Marker == "**",
                italic || found.Marker == "*",
                underline || found.Marker == "++",
                runs,
                depth + 1);
            at = found.Close + found.Marker.Length;
        }

        if (plain.Length > 0)
        {
            runs.Add(new TextRun(plain.ToString(), bold, italic, underline));
        }
    }

    private readonly record struct Opening(string Marker, int Close);

    /// <summary>A marker that opens at <paramref name="at"/> and has a partner later on, or null.</summary>
    private static Opening? Open(string text, int at)
    {
        foreach (var marker in Markers)
        {
            if (string.CompareOrdinal(text, at, marker, 0, marker.Length) != 0)
            {
                continue;
            }

            var start = at + marker.Length;
            if (start >= text.Length || char.IsWhiteSpace(text[start]) || (marker == "*" && text[start] == '*')
                || (marker == "*" && at > 0 && text[at - 1] == '*'))
            {
                return null; // "* item", "a * b" and the middle of "***" are not emphasis
            }

            var close = Close(text, marker, start + 1);
            return close < 0 ? null : new Opening(marker, close);
        }

        return null;
    }

    private static int Close(string text, string marker, int from)
    {
        var i = from;
        while (i <= text.Length - marker.Length)
        {
            i = text.IndexOf(marker, i, StringComparison.Ordinal);
            if (i < 0)
            {
                return -1;
            }

            if (marker == "*" && i + 1 < text.Length && text[i + 1] == '*')
            {
                // "**" inside "*…*" belongs to a bold run; skip the pair and its partner if any.
                var pair = text.IndexOf("**", i + 2, StringComparison.Ordinal);
                i = pair < 0 ? i + 2 : pair + 2;
                continue;
            }

            if (char.IsWhiteSpace(text[i - 1]))
            {
                i += marker.Length;
                continue;
            }

            return i;
        }

        return -1;
    }

    private static List<TextRun> Merge(List<TextRun> runs)
    {
        var merged = new List<TextRun>(runs.Count);
        foreach (var run in runs)
        {
            if (merged.Count > 0 && merged[^1] is var last && last.Bold == run.Bold && last.Italic == run.Italic && last.Underline == run.Underline)
            {
                merged[^1] = last with { Text = last.Text + run.Text };
            }
            else
            {
                merged.Add(run);
            }
        }

        return merged;
    }
}

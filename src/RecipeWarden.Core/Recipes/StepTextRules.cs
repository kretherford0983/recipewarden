using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace RecipeWarden.Core.Recipes;

/// <summary>
/// One step as entered: optional section heading ("For the sauce"), the instruction text, and an optional step
/// heading ("Preheat oven", ADR 0015).
/// </summary>
public sealed record StepText(string? SectionName, string Text, string? Title = null);

/// <summary>A run of steps under one section heading (or none), as shown on the page (BR-138).</summary>
public sealed record StepSection(string? Name, IReadOnlyList<StepText> Steps);

/// <summary>
/// FR-REC-02, W2 step 4, ADR 0015, ADR 0065: steps are typed or pasted one per line. Leading numbering ("1.", "2)",
/// "Step 3:", "-") is removed.
/// <para>BR-138: <c>## Name</c> (or <c>##Name</c>, <c>### Name</c>) starts a section, and so does a short line ending
/// in ":" ("For the sauce:"). <c>**Heading:**</c> (the colon inside or right after the bold) at the start of a step is
/// the step's heading, also on a line of its own just before the step. When the text is a numbered list, lines that
/// follow a numbered item (indented, or not separated by a blank line) continue that step.</para>
/// <para>BR-139: any other bold, italic or underline (<see cref="StepFormat"/>) stays in the step text; headings and
/// section names are plain. A bold line without the colon is bold text, not a heading.</para>
/// </summary>
public static partial class StepTextRules
{
    public const int MaxStepLength = 4000;
    public const int MaxSteps = 200;
    public const int MaxTitleLength = 120;
    private const int MaxHeadingWords = 8;

    [GeneratedRegex(@"^(?:step\s*\d+\s*[:.)-]?|\d+\s*[.)]|[-*•](?=\s))\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Numbering();

    [GeneratedRegex(@"^(?:step\s*\d+\s*[:.)-]?|\d+\s*[.)])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex NumberedItem();

    [GeneratedRegex(@"^(\*\*|__)(?<t>[^*_]{1,120}?)\1(?<p>:?)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex WholeEmphasis();

    [GeneratedRegex(@"^#{2,3}(?!#)\s*(?<n>\S.*)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex SectionMarker();

    private const int MaxSectionLength = 200;

    [GeneratedRegex(@"^(\*\*|__)(?<t>[^*_]{1,120}?)\1(?<p>[:.]?)\s+(?<rest>\S.*)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex LeadIn();

    private sealed class Draft(string? section, string first)
    {
        public string? Section { get; } = section;
        public string First { get; } = first;

        /// <summary>Started by a numbered item; only those take the lines under them (a plain line is one step).</summary>
        public bool Numbered { get; init; }
        public List<string> More { get; } = [];

        /// <summary>BR-138: a "**Heading:**" line on its own just before this step ("**Char corn:**" then "1. Heat…").</summary>
        public string? Heading { get; set; }
    }

    public static IReadOnlyList<StepText> Split(string? text)
    {
        var steps = new List<StepText>();
        if (string.IsNullOrEmpty(text))
        {
            return steps;
        }

        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var numbered = lines.Any(l => NumberedItem().IsMatch(l.Trim()));
        string? section = null;
        Draft? current = null;
        var afterBlank = false;
        var drafts = new List<Draft>();
        string? heading = null;
        for (var n = 0; n < lines.Length; n++)
        {
            var rawLine = lines[n];
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                afterBlank = true;
                continue;
            }

            var indented = rawLine.Length > 0 && char.IsWhiteSpace(rawLine[0]);

            // BR-138: "## Rice" starts a section wherever it is.
            if (SectionMarker().Match(line) is { Success: true } marker && SectionName(marker.Groups["n"].Value) is { } markerName)
            {
                section = markerName;
                heading = null;
                current = null;
                afterBlank = false;
                continue;
            }

            // BR-138: "**Heading:**" on its own line names the step after it.
            if (!indented && HeadingOnly(line) is { } named && NextLine(lines, n) is { } next && !SectionMarker().IsMatch(next)
                && HeadingOnly(next) is null && (!numbered || NumberedItem().IsMatch(next)))
            {
                heading = named;
                current = null;
                afterBlank = false;
                continue;
            }

            // BR-127: "    - As side dish: serve" under a numbered item stays in that step.
            if (numbered && indented && current is { Numbered: true } && !NumberedItem().IsMatch(line) && Numbering().IsMatch(line))
            {
                current.More.Add(Numbering().Replace(line, string.Empty, 1).Trim());
                afterBlank = false;
                continue;
            }

            if (!(numbered && indented && current is { Numbered: true }) && IsSectionHeading(line, out var name))
            {
                section = name;
                current = null;
                afterBlank = false;
                continue;
            }

            if (numbered && current is { Numbered: true } && !Numbering().IsMatch(line) && (indented || !afterBlank))
            {
                current.More.Add(line);
            }
            else
            {
                current = new Draft(section, Numbering().Replace(line, string.Empty, 1).Trim())
                {
                    Heading = heading,
                    Numbered = NumberedItem().IsMatch(line),
                };
                heading = null;
                drafts.Add(current);
                if (!numbered)
                {
                    current = null;
                }
            }

            afterBlank = false;
        }

        foreach (var d in drafts)
        {
            if (Finish(d) is { } step)
            {
                steps.Add(step);
            }
        }

        return steps;
    }

    private static bool IsSectionHeading(string line, out string name)
    {
        name = string.Empty;
        if (!line.EndsWith(':') || line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > MaxHeadingWords
            || Numbering().IsMatch(line))
        {
            return false;
        }

        name = SectionName(line) ?? string.Empty;
        return name.Length > 0;
    }

    private static string? SectionName(string text)
    {
        var name = StepFormat.Plain(text.Trim()).Trim().TrimEnd(':').Trim();
        if (name.Length > MaxSectionLength)
        {
            name = name[..MaxSectionLength].TrimEnd();
        }

        return name.Length == 0 ? null : name;
    }

    /// <summary>The heading of a "**Heading:**" (or "**Heading**:") line, or null.</summary>
    private static string? HeadingOnly(string line) =>
        WholeEmphasis().Match(line) is { Success: true } m && IsHeadingWords(m) ? m.Groups["t"].Value : null;

    private static bool IsHeadingWords(Match m) =>
        m.Groups["p"].Value == ":" || m.Groups["t"].Value.TrimEnd().EndsWith(':');

    private static string? NextLine(string[] lines, int index)
    {
        for (var i = index + 1; i < lines.Length; i++)
        {
            if (lines[i].Trim().Length > 0)
            {
                return lines[i].Trim();
            }
        }

        return null;
    }

    private static StepText? Finish(Draft d)
    {
        string? title = null;
        var body = new List<string>();
        if (d.Heading is not null)
        {
            title = d.Heading;
            body.Add(d.First);
        }
        else if (HeadingOnly(d.First) is { } whole && d.More.Count > 0)
        {
            title = whole;
        }
        else if (LeadIn().Match(d.First) is { Success: true } lead && IsHeadingWords(lead))
        {
            title = lead.Groups["t"].Value;
            body.Add(lead.Groups["rest"].Value);
        }
        else if (d.First.Length > 0)
        {
            body.Add(d.First);
        }

        body.AddRange(d.More);
        var text = StepFormat.Normalize(string.Join(' ', body.Where(b => b.Length > 0))).Trim();
        title = title is null ? null : Title(title);
        if (text.Length == 0)
        {
            return string.IsNullOrEmpty(title) ? null : new StepText(d.Section, title);
        }

        return new StepText(d.Section, text, string.IsNullOrEmpty(title) ? null : title);
    }

    /// <summary>Headings are plain: emphasis markers and a closing ":" or "." are removed (SEC-22, ADR 0065).</summary>
    private static string Title(string text) => StepFormat.Plain(text.Trim()).Trim().TrimEnd(':', '.').Trim();

    /// <summary>
    /// Back to editable text (BR-138), writing <c>## Name</c> whenever the section changes. When any step has a heading
    /// the steps are written as a numbered list, restarting at 1 in each section, with "1. **Heading:**" and the text
    /// indented on the next line, which <see cref="Split"/> reads back.
    /// </summary>
    public static string Join(IEnumerable<StepText> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var list = steps.ToList();
        var numbered = list.Any(s => s.Title is not null);
        var sb = new StringBuilder();
        string? section = null;
        var n = 0;
        foreach (var step in list)
        {
            if (step.SectionName is not null && !string.Equals(step.SectionName, section, StringComparison.Ordinal))
            {
                sb.Append("## ").Append(step.SectionName).Append('\n');
                n = 0;
            }

            section = step.SectionName;
            if (!numbered)
            {
                sb.Append(step.Text).Append('\n');
                continue;
            }

            n++;
            sb.Append(n.ToString(CultureInfo.InvariantCulture)).Append(". ");
            if (step.Title is not null)
            {
                sb.Append("**").Append(step.Title).Append(":**\n   ");
            }

            sb.Append(step.Text).Append('\n');
        }

        return sb.ToString().TrimEnd('\n');
    }

    /// <summary>BR-138: the steps grouped by section, in order; each group is numbered from 1 where it is shown.</summary>
    public static IReadOnlyList<StepSection> Sections(IEnumerable<StepText> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var groups = new List<(string? Name, List<StepText> Steps)>();
        foreach (var step in steps)
        {
            if (groups.Count == 0 || !string.Equals(groups[^1].Name, step.SectionName, StringComparison.Ordinal))
            {
                groups.Add((step.SectionName, []));
            }

            groups[^1].Steps.Add(step);
        }

        return groups.Select(g => new StepSection(g.Name, g.Steps)).ToList();
    }

    public static string? Validate(IReadOnlyCollection<StepText> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (steps.Count > MaxSteps)
        {
            return "A recipe can have at most 200 steps";
        }

        if (steps.Any(s => s.Title is { Length: > MaxTitleLength }))
        {
            return "A step heading is limited to 120 characters";
        }

        return steps.Any(s => s.Text.Length > MaxStepLength) ? "Each step is limited to 4000 characters" : null;
    }
}

using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using RecipeWarden.Core.Recipes;

namespace RecipeWarden.Web.Content;

/// <summary>
/// BR-139, SEC-22, ADR 0065: step text with its bold, italic and underline (<see cref="StepFormat"/>) as
/// <c>&lt;strong&gt;</c>, <c>&lt;em&gt;</c> and <c>&lt;u&gt;</c>. The tags are built here with <see cref="TagBuilder"/>;
/// the text inside them is always HTML-encoded, so nothing typed or imported can add markup. No sanitizer is needed
/// because no HTML is ever parsed from the text.
/// </summary>
public static class StepTextHtml
{
    /// <summary>The whole step text.</summary>
    public static IHtmlContent Render(string? text)
    {
        var content = new HtmlContentBuilder();
        foreach (var run in StepFormat.Runs(text))
        {
            content.AppendHtml(Run(run));
        }

        return content;
    }

    /// <summary>One run: encoded text inside the tags its emphasis needs (outermost strong, then em, then u).</summary>
    public static IHtmlContent Run(TextRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        IHtmlContent content = new HtmlContentBuilder().Append(run.Text);
        if (run.Underline)
        {
            content = Wrap("u", content);
        }

        if (run.Italic)
        {
            content = Wrap("em", content);
        }

        if (run.Bold)
        {
            content = Wrap("strong", content);
        }

        return content;
    }

    private static TagBuilder Wrap(string tag, IHtmlContent inner)
    {
        var builder = new TagBuilder(tag);
        builder.InnerHtml.AppendHtml(inner);
        return builder;
    }
}

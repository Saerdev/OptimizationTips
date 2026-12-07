using Markdig;
using Microsoft.AspNetCore.Components;

namespace OptimizationTips.Web.Services;

public static class MarkdownRenderer
{
    static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseEmphasisExtras()
        .UseAutoLinks()
        .Build();

    // Lesson markdown is authored in this repository, not by users, so rendering it as HTML is safe.
    public static MarkupString Render(string? markdown) =>
        new(string.IsNullOrWhiteSpace(markdown) ? "" : Markdown.ToHtml(markdown, Pipeline));
}

using Markdig;

namespace ArenaMonitor.Services;

/// <summary>The bot notes in the repository (roadmap, results log, search design, hand-off), as HTML.</summary>
public sealed class Docs(MonitorPaths paths)
{
    static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

    public static readonly IReadOnlyList<(string Slug, string File, string Title)> Pages =
    [
        ("results", "BOT-ROADMAP.md", "Results log"),
        ("roadmap", "BOT-ROADMAP.md", "Roadmap"),
        ("search", "SEARCH.md", "How the search works"),
        ("handoff", "BOT-HANDOFF.md", "Hand-off notes"),
    ];

    /// <summary>The page's HTML, or null if the repository or file isn't there. "results" is the roadmap's results log alone.</summary>
    public string? Html(string slug)
    {
        var page = Pages.FirstOrDefault(x => x.Slug == slug);
        if (page.File is null || paths.Repository is null)
            return null;
        var path = Path.Combine(paths.Repository, page.File);
        if (!File.Exists(path))
            return null;
        var text = File.ReadAllText(path);
        if (slug == "results")
            text = Section(text, "## Results log");
        return Markdown.ToHtml(text, Pipeline);
    }

    /// <summary>A level-two section, from its heading to the next.</summary>
    static string Section(string text, string heading)
    {
        var start = text.IndexOf(heading, StringComparison.Ordinal);
        if (start < 0)
            return text;
        var next = text.IndexOf("\n## ", start + heading.Length, StringComparison.Ordinal);
        return next < 0 ? text[start..] : text[start..next];
    }
}

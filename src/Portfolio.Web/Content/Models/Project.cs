namespace Portfolio.Web.Content.Models;

public sealed record Project
{
    public required string Title { get; init; }

    public required string Slug { get; init; }

    public required string Tagline { get; init; }

    public required IReadOnlyList<string> Roles { get; init; }

    /// <summary>Raw header value: an integer such as "4", or "solo". Checked by validation.</summary>
    public required string Team { get; init; }

    public required string Engine { get; init; }

    public required string Context { get; init; }

    public required ProjectType Type { get; init; }

    /// <summary>Cover file in the project folder. Required for <see cref="ProjectSize.Full"/>; optional and never shown for <see cref="ProjectSize.Mini"/>.</summary>
    public string? Cover { get; init; }

    public string? CoverAlt { get; init; }

    public ProjectSize Size { get; init; } = ProjectSize.Full;

    /// <summary>The Markdown write-up (everything after the YAML header), unrendered.</summary>
    public required string Body { get; init; }

    public int? Year { get; init; }

    public int? Order { get; init; }

    public bool Featured { get; init; }

    public bool Draft { get; init; }

    /// <summary>Name of the folder under <c>content/projects</c> this project was loaded from; set by the loader. Empty when not loaded from disk.</summary>
    public string Folder { get; init; } = string.Empty;

    /// <summary>Optional external page (absolute https). When set, the project's card links there instead of to its detail page.</summary>
    public string? Url { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public IReadOnlyList<string> Highlights { get; init; } = [];

    public IReadOnlyList<ProjectMedia> Media { get; init; } = [];

    public IReadOnlyList<ProjectLink> Links { get; init; } = [];
}

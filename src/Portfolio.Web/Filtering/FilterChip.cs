namespace Portfolio.Web.Filtering;

/// <summary>One filter link. <see cref="Href"/> is the page URL after clicking it (the chip's group toggled, the other group kept).</summary>
public sealed record FilterChip(string Label, bool IsActive, string Href);

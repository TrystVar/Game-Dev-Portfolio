namespace Portfolio.Web.Content.Media;

/// <summary>Input for the _ExternalLink partial: a link that opens in a new tab, with a leading glyph named by <paramref name="Icon"/>.</summary>
public sealed record ExternalLinkModel(string Url, string Label, string Icon);

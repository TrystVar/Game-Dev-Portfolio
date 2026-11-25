namespace Portfolio.Web.Content.Models;

public sealed record ProjectMedia
{
    public required MediaKind Kind { get; init; }

    public required string Src { get; init; }

    public required string Alt { get; init; }
}

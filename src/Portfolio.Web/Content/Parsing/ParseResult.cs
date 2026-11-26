namespace Portfolio.Web.Content.Parsing;

public sealed record ParseResult<T>(T? Value, IReadOnlyList<ContentError> Errors)
    where T : class;

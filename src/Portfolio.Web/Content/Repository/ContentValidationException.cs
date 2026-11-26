using Portfolio.Web.Content.Parsing;

namespace Portfolio.Web.Content.Repository;

/// <summary>Thrown at startup when content has errors. The message lists every error, naming file and field.</summary>
public sealed class ContentValidationException(IReadOnlyList<ContentError> errors)
    : Exception(BuildMessage(errors))
{
    public IReadOnlyList<ContentError> Errors { get; } = errors;

    private static string BuildMessage(IReadOnlyList<ContentError> errors) =>
        $"Content validation failed with {errors.Count} error(s):{Environment.NewLine}"
        + string.Join(Environment.NewLine, errors.Select(e => "  - " + e));
}

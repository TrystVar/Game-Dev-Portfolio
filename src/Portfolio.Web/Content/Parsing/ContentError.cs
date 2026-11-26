namespace Portfolio.Web.Content.Parsing;

/// <summary>One problem in a content file. <paramref name="Field"/> is empty when the whole file is at fault.</summary>
public sealed record ContentError(string File, string Field, string Message)
{
    public override string ToString() =>
        Field.Length == 0 ? $"{File}: {Message}" : $"{File}: field '{Field}': {Message}";
}

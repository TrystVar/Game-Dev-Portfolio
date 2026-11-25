using Portfolio.Web.Content.Models;

namespace Portfolio.Web.Content.Validation;

/// <summary>A parsed project with where it came from: its <c>index.md</c> path and its folder path.</summary>
public sealed record ProjectSource(string File, string Directory, Project Project);

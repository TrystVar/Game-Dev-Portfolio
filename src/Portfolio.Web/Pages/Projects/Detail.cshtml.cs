using System.Globalization;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Portfolio.Web.Content.Media;
using Portfolio.Web.Content.Models;
using Portfolio.Web.Content.Rendering;
using Portfolio.Web.Content.Repository;

namespace Portfolio.Web.Pages.Projects;

public class DetailModel(IContentStore content) : PageModel
{
    public Project Project { get; private set; } = null!;

    /// <summary>Rendered write-up, or null when there is none. Output of the safe renderer only.</summary>
    public HtmlString? WriteUp { get; private set; }

    /// <summary>Rendered "What I learned" section body, or null when there is none.</summary>
    public HtmlString? Learned { get; private set; }

    /// <summary>"Solo" or "N people"; null when the value is blank.</summary>
    public string? TeamText { get; private set; }

    /// <summary>Cover then media in order; empty for mini-projects.</summary>
    public IReadOnlyList<MediaBlockItem> MediaItems { get; private set; } = [];

    public string TypeText => Project.Type switch
    {
        ProjectType.Solo => "Solo",
        ProjectType.Team => "Team",
        ProjectType.Mod => "Mod",
        ProjectType.Thesis => "Thesis",
        _ => throw new InvalidOperationException($"Unmapped project type {Project.Type}."),
    };

    public IActionResult OnGet(string slug)
    {
        var project = content.GetProject(slug);
        if (project is null)
        {
            return NotFound();
        }

        Project = project;
        var (writeUp, learned) = ProjectBody.Split(project.Body);
        WriteUp = Render(writeUp);
        Learned = Render(learned, demoteHeadings: 1);
        MediaItems = MediaBlock.For(project);
        TeamText = FormatTeam(project.Team);
        return Page();
    }

    private static HtmlString? Render(string markdown, int demoteHeadings = 0) =>
        string.IsNullOrWhiteSpace(markdown) ? null : new HtmlString(MarkdownRenderer.Render(markdown, demoteHeadings));

    private static string? FormatTeam(string team)
    {
        var value = team.Trim();
        if (value.Length == 0)
        {
            return null;
        }

        if (value.Equals("solo", StringComparison.OrdinalIgnoreCase))
        {
            return "Solo";
        }

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? (n == 1 ? "1 person" : $"{n} people")
            : value;
    }
}

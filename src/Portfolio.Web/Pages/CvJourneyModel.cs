using Portfolio.Web.Content.Models;

namespace Portfolio.Web.Pages;

public sealed record CvJourneyModel(string Id, string Heading, IReadOnlyList<CvEntry> Entries);

namespace Portfolio.Web.Filtering;

/// <summary>Model for the chip partial: the chips plus the id of the visible label that names their list and the group name ("role" or "type") filter.js uses.</summary>
public sealed record FilterChipList(IReadOnlyList<FilterChip> Chips, string LabelId, string Group);

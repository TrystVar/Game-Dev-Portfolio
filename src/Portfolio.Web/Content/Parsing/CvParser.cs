using Portfolio.Web.Content.Models;

namespace Portfolio.Web.Content.Parsing;

/// <summary>Reads <c>cv.yml</c>. Dates stay raw text (YYYY, YYYY-MM or Present); entries keep file order.</summary>
public static class CvParser
{
    public static ParseResult<CvProfile> Parse(string file, string yaml)
    {
        var errors = new List<ContentError>();
        var root = YamlFields.Root(yaml, file, errors);
        if (root is null)
        {
            return new ParseResult<CvProfile>(null, errors);
        }

        var cv = new CvProfile
        {
            Experience = ReadEntries(root, "experience"),
            Education = ReadEntries(root, "education"),
            Skills = root.Items("skills").Select(ReadSkillGroup).OfType<SkillGroup>().ToList(),
            Languages = root.Items("languages").Select(ReadLanguage).OfType<LanguageSkill>().ToList(),
        };
        return new ParseResult<CvProfile>(errors.Count == 0 ? cv : null, errors);
    }

    private static List<CvEntry> ReadEntries(YamlFields root, string section) =>
        root.Items(section).Select(ReadEntry).OfType<CvEntry>().ToList();

    private static CvEntry? ReadEntry(YamlFields f)
    {
        var title = f.RequiredString("title");
        var organisation = f.RequiredString("organisation");
        var place = f.RequiredString("place");
        var start = f.RequiredString("start");
        var end = f.RequiredString("end");
        var note = f.OptionalString("note");
        var points = f.StringList("points");
        var tags = f.StringList("tags");
        if (title is null || organisation is null || place is null || start is null || end is null)
        {
            return null;
        }

        return new CvEntry
        {
            Title = title,
            Organisation = organisation,
            Place = place,
            Start = start,
            End = end,
            Note = note,
            Points = points,
            Tags = tags,
        };
    }

    private static SkillGroup? ReadSkillGroup(YamlFields f)
    {
        var group = f.RequiredString("group");
        var items = f.StringList("items");
        return group is null ? null : new SkillGroup { Group = group, Items = items };
    }

    private static LanguageSkill? ReadLanguage(YamlFields f)
    {
        var name = f.RequiredString("name");
        var level = f.RequiredString("level");
        return name is null || level is null ? null : new LanguageSkill { Name = name, Level = level };
    }
}

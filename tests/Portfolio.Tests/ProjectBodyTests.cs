using Portfolio.Web.Content.Rendering;

namespace Portfolio.Tests;

public class ProjectBodyTests
{
    [Fact]
    public void No_heading_means_everything_is_write_up()
    {
        var (writeUp, learned) = ProjectBody.Split("Intro.\n\n## Other\n\nText.");

        Assert.Equal("Intro.\n\n## Other\n\nText.", writeUp);
        Assert.Equal(string.Empty, learned);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n ")]
    public void Empty_body_gives_empty_parts(string body)
    {
        var (writeUp, learned) = ProjectBody.Split(body);

        Assert.Equal(string.Empty, writeUp);
        Assert.Equal(string.Empty, learned);
    }

    [Fact]
    public void Learned_section_last()
    {
        var (writeUp, learned) = ProjectBody.Split("Intro.\n\n## What I learned\n\nA lot.\n\nMore.\n");

        Assert.Equal("Intro.", writeUp);
        Assert.Equal("A lot.\n\nMore.", learned);
    }

    [Fact]
    public void Learned_section_in_the_middle_leaves_the_rest_in_write_up()
    {
        var (writeUp, learned) = ProjectBody.Split("Intro.\n\n## What I learned\n\nLessons.\n\n## Postmortem\n\nAfter.\n");

        Assert.Equal("Intro.\n\n## Postmortem\n\nAfter.", writeUp);
        Assert.Equal("Lessons.", learned);
    }

    [Fact]
    public void Learned_section_first()
    {
        var (writeUp, learned) = ProjectBody.Split("## What I learned\n\nLessons.\n\n## Rest\n\nBody.");

        Assert.Equal("## Rest\n\nBody.", writeUp);
        Assert.Equal("Lessons.", learned);
    }

    [Theory]
    [InlineData("## what i learned")]
    [InlineData("##   WHAT I LEARNED   ")]
    [InlineData("## What I Learned")]
    public void Heading_match_is_case_insensitive_and_trimmed(string heading)
    {
        var (writeUp, learned) = ProjectBody.Split($"Intro.\n\n{heading}\n\nLessons.");

        Assert.Equal("Intro.", writeUp);
        Assert.Equal("Lessons.", learned);
    }

    [Fact]
    public void Heading_with_no_content_gives_empty_learned()
    {
        var (writeUp, learned) = ProjectBody.Split("Intro.\n\n## What I learned\n");

        Assert.Equal("Intro.", writeUp);
        Assert.Equal(string.Empty, learned);
    }

    [Theory]
    [InlineData("```")]
    [InlineData("~~~")]
    public void Heading_inside_a_code_fence_is_ignored(string fence)
    {
        var body = $"Intro.\n\n{fence}\n## What I learned\nnot a heading\n{fence}\n\nOutro.";

        var (writeUp, learned) = ProjectBody.Split(body);

        Assert.Equal(body, writeUp);
        Assert.Equal(string.Empty, learned);
    }

    [Fact]
    public void Real_heading_after_a_fence_is_found_and_fenced_h2_does_not_end_it()
    {
        var body = "```\n## What I learned\n```\n\n## What I learned\n\nReal.\n\n```\n## Not an end\n```\n\nStill learned.";

        var (writeUp, learned) = ProjectBody.Split(body);

        Assert.Equal("```\n## What I learned\n```", writeUp);
        Assert.Equal("Real.\n\n```\n## Not an end\n```\n\nStill learned.", learned);
    }

    [Fact]
    public void Other_heading_levels_do_not_match_or_end_the_section()
    {
        var (writeUp, learned) = ProjectBody.Split("# What I learned\n\nA.\n\n## What I learned\n\nB.\n\n### Sub\n\nC.");

        Assert.Equal("# What I learned\n\nA.", writeUp);
        Assert.Equal("B.\n\n### Sub\n\nC.", learned);
    }

    [Fact]
    public void Handles_crlf_line_endings()
    {
        var (writeUp, learned) = ProjectBody.Split("Intro.\r\n\r\n## What I learned\r\n\r\nLessons.\r\n");

        Assert.Equal("Intro.", writeUp);
        Assert.Equal("Lessons.", learned);
    }
}

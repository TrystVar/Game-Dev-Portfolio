using Portfolio.Web.Content.Rendering;

namespace Portfolio.Tests;

public class ProjectBodyEdgeCaseTests
{
    [Theory]
    [InlineData("## What I learned   ")]
    [InlineData("## What I learned\t")]
    [InlineData("##\tWhat I learned")]
    [InlineData("   ## What I learned")]
    [InlineData("## What I learned ##")]
    [InlineData("## What I learned #")]
    public void Heading_variants_that_markdown_treats_as_the_same_h2_are_the_learned_section(string heading)
    {
        var (writeUp, learned) = ProjectBody.Split($"Intro.\n\n{heading}\n\nLessons.");

        Assert.Equal("Intro.", writeUp);
        Assert.Equal("Lessons.", learned);
    }

    [Theory]
    [InlineData("## What I learned!")]
    [InlineData("## What I learned:")]
    [InlineData("## What I learned?")]
    [InlineData("## What I Learned (so far)")]
    [InlineData("## What I have learned")]
    [InlineData("## What  I  learned")]
    [InlineData("    ## What I learned")]
    [InlineData("### What I learned")]
    [InlineData("#### What I learned")]
    [InlineData("## What I learned and more")]
    [InlineData("What I learned\n----------")]
    [InlineData("##What I learned")]
    [InlineData("What I learned\n---")]
    public void Non_matching_headings_leave_everything_in_the_write_up(string heading)
    {
        var body = $"Intro.\n\n{heading}\n\nText.";

        var (writeUp, learned) = ProjectBody.Split(body);

        Assert.Equal(body, writeUp);
        Assert.Equal(string.Empty, learned);
    }

    [Fact]
    public void Stray_hash_line_without_space_does_not_end_the_learned_section()
    {
        var (writeUp, learned) = ProjectBody.Split("Intro.\n\n## What I learned\n\nA.\n\n##foo\n\nB.");

        Assert.Equal("Intro.", writeUp);
        Assert.Equal("A.\n\n##foo\n\nB.", learned);
    }

    [Fact]
    public void Body_with_only_the_learned_heading_gives_two_empty_parts()
    {
        var (writeUp, learned) = ProjectBody.Split("## What I learned");

        Assert.Equal(string.Empty, writeUp);
        Assert.Equal(string.Empty, learned);
    }

    [Fact]
    public void Learned_heading_at_very_end_without_newline()
    {
        var (writeUp, learned) = ProjectBody.Split("Intro.\n## What I learned");

        Assert.Equal("Intro.", writeUp);
        Assert.Equal(string.Empty, learned);
    }

    [Fact]
    public void Learned_section_at_end_of_file_with_trailing_blank_lines()
    {
        var (writeUp, learned) = ProjectBody.Split("Intro.\n\n## What I learned\n\nLast words.\n\n\n\n");

        Assert.Equal("Intro.", writeUp);
        Assert.Equal("Last words.", learned);
    }

    [Fact]
    public void Duplicate_learned_headings_first_wins_and_second_ends_it_and_stays_in_write_up()
    {
        var (writeUp, learned) = ProjectBody.Split("Intro.\n\n## What I learned\n\nFirst.\n\n## What I learned\n\nSecond.");

        Assert.Equal("Intro.\n\n## What I learned\n\nSecond.", writeUp);
        Assert.Equal("First.", learned);
    }

    [Fact]
    public void Duplicate_ordinary_headings_are_untouched()
    {
        var body = "## Notes\n\nA.\n\n## Notes\n\nB.";

        var (writeUp, learned) = ProjectBody.Split(body);

        Assert.Equal(body, writeUp);
        Assert.Equal(string.Empty, learned);
    }

    [Fact]
    public void Content_is_not_lost_or_duplicated_when_learned_is_in_the_middle()
    {
        var (writeUp, learned) = ProjectBody.Split("A.\n\n## What I learned\n\nB.\n\n## C\n\nD.");

        Assert.Equal("A.\n\n## C\n\nD.", writeUp);
        Assert.Equal("B.", learned);
    }

    [Fact]
    public void Heading_inside_a_longer_tilde_fence_is_ignored_even_with_short_inner_fence_lines()
    {
        var body = "~~~~\n~~~\n## What I learned\n~~~\n~~~~\n\nOutro.";

        var (writeUp, learned) = ProjectBody.Split(body);

        Assert.Equal(body, writeUp);
        Assert.Equal(string.Empty, learned);
    }

    [Fact]
    public void Backtick_fence_is_not_closed_by_tildes()
    {
        var body = "```\n~~~\n## What I learned\n```\n\nOutro.";

        var (writeUp, learned) = ProjectBody.Split(body);

        Assert.Equal(body, writeUp);
        Assert.Equal(string.Empty, learned);
    }

    [Fact]
    public void Unclosed_fence_swallows_the_rest_so_a_later_heading_is_not_found()
    {
        var body = "Intro.\n\n```\ncode\n## What I learned\n\nText.";

        var (writeUp, learned) = ProjectBody.Split(body);

        Assert.Equal(body, writeUp);
        Assert.Equal(string.Empty, learned);
    }

    [Fact]
    public void Fenced_code_with_info_string_is_recognised()
    {
        var body = "```csharp title=\"x\"\n## What I learned\n```\n\n## What I learned\n\nReal.";

        var (writeUp, learned) = ProjectBody.Split(body);

        Assert.Equal("```csharp title=\"x\"\n## What I learned\n```", writeUp);
        Assert.Equal("Real.", learned);
    }

    [Fact]
    public void Four_space_indented_heading_is_code_not_a_heading()
    {
        var body = "Intro.\n\n    ## What I learned\n\nText.";

        var (writeUp, learned) = ProjectBody.Split(body);

        Assert.Equal(body, writeUp);
        Assert.Equal(string.Empty, learned);
    }

    [Fact]
    public void Four_space_indented_h2_inside_learned_does_not_end_it()
    {
        var (writeUp, learned) = ProjectBody.Split("## What I learned\n\nText.\n\n    ## Not a heading\n\nMore.");

        Assert.Equal(string.Empty, writeUp);
        Assert.Equal("Text.\n\n    ## Not a heading\n\nMore.", learned);
    }

    [Fact]
    public void Indented_code_fence_lookalike_four_spaces_does_not_open_a_fence()
    {
        var body = "    ```\n\n## What I learned\n\nReal.";

        var (writeUp, learned) = ProjectBody.Split(body);

        Assert.Equal("```", writeUp); // Join trims the indent; the point is that "Real." was found
        Assert.Equal("Real.", learned);
    }

    [Fact]
    public void Lone_carriage_returns_are_treated_as_line_breaks()
    {
        var (writeUp, learned) = ProjectBody.Split("Intro.\r\r## What I learned\r\rLessons.");

        Assert.Equal("Intro.", writeUp);
        Assert.Equal("Lessons.", learned);
    }

    [Fact]
    public void Mixed_line_endings()
    {
        var (writeUp, learned) = ProjectBody.Split("Intro.\n\r\n## What I learned\r\n\nLessons.\r\n## After\n\nTail.");

        Assert.Equal("Intro.\n\n## After\n\nTail.", writeUp);
        Assert.Equal("Lessons.", learned);
    }

    [Fact]
    public void Unicode_and_very_long_bodies_do_not_throw()
    {
        var filler = string.Concat(Enumerable.Repeat("Spelet är klart \U0001F3AE.\n\n", 50_000));

        var (writeUp, learned) = ProjectBody.Split(filler + "## What I learned\n\nÅsa lärde sig.");

        Assert.StartsWith("Spelet", writeUp);
        Assert.Equal("Åsa lärde sig.", learned);
    }

    [Theory]
    [InlineData("#")]
    [InlineData("##")]
    [InlineData("## ")]
    [InlineData("```")]
    [InlineData("~~~~~~~~")]
    [InlineData("\0")]
    [InlineData("\n\n\n")]
    [InlineData("## What I learned\n## What I learned\n## What I learned")]
    public void Odd_bodies_do_not_throw(string body)
    {
        var exception = Record.Exception(() => ProjectBody.Split(body));

        Assert.Null(exception);
    }

    [Fact]
    public void Split_parts_render_without_live_html()
    {
        var (writeUp, learned) = ProjectBody.Split("<script>a</script>\n\n## What I learned\n\n<img src=x onerror=y>");

        Assert.DoesNotContain("<script", MarkdownRenderer.Render(writeUp), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<img", MarkdownRenderer.Render(learned), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Empty_learned_renders_to_empty_html()
    {
        var (_, learned) = ProjectBody.Split("Intro.\n\n## What I learned\n");

        Assert.Equal(string.Empty, MarkdownRenderer.Render(learned));
    }
}

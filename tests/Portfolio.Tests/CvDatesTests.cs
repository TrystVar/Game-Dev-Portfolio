using Portfolio.Web.Content.Models;

namespace Portfolio.Tests;

public class CvDatesTests
{
    [Theory]
    [InlineData("October 2025", "2025")]
    [InlineData("2021", "2021")]
    [InlineData("Sept 2024 - ongoing", "2024")]
    [InlineData("Present", "Present")]
    [InlineData("  Present ", "Present")]
    public void YearOf_returns_the_first_four_digit_year_or_the_text_as_written(string date, string expected) =>
        Assert.Equal(expected, CvDates.YearOf(date));
}

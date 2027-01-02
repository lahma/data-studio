namespace DataStudio.Marten.Tests.Conventions;

/// <summary>UX3-LISTS-B: the Activity page's filter row (D55).</summary>
public partial class StylesheetTests
{
    private const string Ux3ListsBHeader = "UX3-LISTS-B: the Activity page's filter row (D55)";

    private static string Ux3ListsBSection() => SectionOf(Ux3ListsBHeader);

    [Fact]
    public void The_activity_filter_row_wraps_with_a_gap_and_adds_no_margin_of_its_own()
    {
        string section = Ux3ListsBSection();

        Declaration(".ms-activity-toolbar", "display", section).Should().Be("flex");
        Declaration(".ms-activity-toolbar", "flex-flow", section).Should().Be("row wrap");
        Rule(".ms-activity-toolbar", section).Should().NotContain("margin", "the page's own gap spaces the row");
    }
}

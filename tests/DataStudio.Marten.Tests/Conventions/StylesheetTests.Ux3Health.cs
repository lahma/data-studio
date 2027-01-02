namespace DataStudio.Marten.Tests.Conventions;

/// <summary>
/// UX3-HEALTH: the Health page's section (D55), appended in cascade order (D26). A section re-declares by source order, so a class it
/// declares that an earlier rule already owns is changed by it everywhere it is used.
/// </summary>
public partial class StylesheetTests
{
    private const string Ux3HealthHeader = "UX3-HEALTH: the Health page is a report of folded rows (D55)";

    private static string Ux3HealthSection() => SectionOf(Ux3HealthHeader);

    /// <summary>The heading round a row's title is for the heading list, not for the eye: no box, no size, no weight, no margin.</summary>
    [Fact]
    public void The_findings_heading_takes_no_box_size_weight_or_margin_of_its_own()
    {
        string section = Ux3HealthSection();

        Declaration(".ms-finding-heading", "display", section).Should().Be("contents");
        Declaration(".ms-finding-heading", "margin", section).Should().Be("0");
        Declaration(".ms-finding-heading", "font-size", section).Should().Be("inherit");
        Declaration(".ms-finding-heading", "font-weight", section).Should().Be("inherit");
    }

    [Fact]
    public void The_rows_of_an_area_sit_close_in_a_column_that_may_shrink()
    {
        string section = Ux3HealthSection();

        Declaration(".ms-health-rows", "display", section).Should().Be("flex");
        Declaration(".ms-health-rows", "flex-direction", section).Should().Be("column");
        Declaration(".ms-health-rows", "gap", section).Should().Be("var(--ms-space-xs)");
        Declaration(".ms-health-rows", "min-width", section).Should().Be("0", "a long unbroken word in a row never widens the page (D25)");
        Declaration(".ms-health-row-detail", "min-width", section).Should().Be("0");
    }
}

namespace DataStudio.Marten.Tests.Conventions;

/// <summary>
/// UX3-STORE-REPORTS: the section of the Configuration, Schema, Dead letters and Event flow pages (D55).
/// </summary>
public partial class StylesheetTests
{
    private const string Ux3StoreReportsHeader = "UX3-STORE-REPORTS: Configuration, Schema, Dead letters and Event flow are lists and reports (D55)";

    private static string Ux3StoreReportsSection() => SectionOf(Ux3StoreReportsHeader);

    /// <summary>No negative margin: the quiet page's budget is met by what a bar gives back, never by pulling a block over the one above it.</summary>
    [Fact]
    public void The_section_pulls_no_block_over_its_neighbour()
    {
        Ux3StoreReportsSection().Should().NotContain("calc(-1");
    }

    [Fact]
    public void A_heading_row_aligns_the_hint_to_the_headings_baseline()
    {
        Declaration(".ms-heading-row", "align-items", Ux3StoreReportsSection()).Should().Be("baseline");
    }

    /// <summary>
    /// The earlier rule that gives a group heading no space above it as the first child of its box matches a heading that is the first child of its row, so the row of a group heading
    /// takes the heading's space and the heading none.
    /// </summary>
    [Fact]
    public void A_group_heading_row_has_the_space_above_that_a_group_heading_has()
    {
        string section = Ux3StoreReportsSection();

        Declaration(".ms-heading-row-group", "margin", section).Should().Be("var(--ms-space-md) 0 var(--ms-space-xs)");
        Declaration(".ms-heading-row-group > *", "margin", section).Should().Be("0");
    }

    [Fact]
    public void A_heading_row_puts_the_heading_and_its_hint_side_by_side()
    {
        string section = Ux3StoreReportsSection();

        Declaration(".ms-heading-row", "display", section).Should().Be("flex");
    }

    [Fact]
    public void The_dead_letters_bars_give_back_the_margins_that_pushed_the_table_down()
    {
        string section = Ux3StoreReportsSection();

        Declaration(".ms-dl-views-snug", "margin-top", section).Should().Be("0");
        Declaration(".ms-dl-views-snug", "margin-bottom", section).Should().Be("0");
        Declaration(".ms-dl-filters-snug", "margin-bottom", section).Should().Be("0");
        Declaration(".ms-dl-filters-snug", "padding-block", section).Should().Be("var(--ms-space-xs)");
    }
}

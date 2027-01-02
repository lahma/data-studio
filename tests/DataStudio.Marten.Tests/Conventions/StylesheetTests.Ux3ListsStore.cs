namespace DataStudio.Marten.Tests.Conventions;

/// <summary>
/// UX3-LISTS-STORE: the section of the store kit's list pages (D55). It carries only new classes: the rules it corrects
/// belong to earlier sections, whose classes it must not change everywhere they are used.
/// </summary>
public partial class StylesheetTests
{
    private const string Ux3ListsStoreHeader = "UX3-LISTS-STORE: the store kit's list pages (D55)";

    private static string Ux3ListsStoreSection() => SectionOf(Ux3ListsStoreHeader);

    [Fact]
    public void The_filters_stay_on_one_row_and_the_feed_keeps_its_types_two_rows_high()
    {
        string section = Ux3ListsStoreSection();

        Declaration(".ms-lists-filter-input", "width", section).Should().Be("16rem");
        Declaration(".ms-lists-filter-input", "max-width", section).Should().Be("100%");
        Declaration(".ms-lists-feed-types", "max-height", section).Should().Be("3.75rem");
        Declaration(".ms-lists-feed-types-filter", "max-width", section).Should().NotBeNullOrEmpty("the types stay beside the other filters instead of taking the first row");
        Declaration(".ms-lists-control-row", "display", section).Should().Be("flex");
    }
}

namespace DataStudio.Marten.Tests.Conventions;

/// <summary>
/// UX3-PROJECTIONS: the Projections page's status line and its folded daemon panel (D55). A section re-declares by source order,
/// so a class it declares that an earlier rule owns is changed everywhere it is used; every class here is new.
/// </summary>
public partial class StylesheetTests
{
    private const string Ux3ProjectionsHeader = "UX3-PROJECTIONS: the Projections page's status line and its folded daemon panel (D55)";

    private static string Ux3ProjectionsSection() => SectionOf(Ux3ProjectionsHeader);

    [Fact]
    public void The_daemon_status_is_one_wrapping_line_and_the_folded_panel_is_a_section_of_the_card_not_a_frame_in_it()
    {
        string section = Ux3ProjectionsSection();

        Declaration(".ms-daemon-status", "display", section).Should().Be("flex");
        Declaration(".ms-daemon-status", "flex-flow", section).Should().Be("row wrap");
        Declaration(".ms-daemon-folded > details", "border", section).Should().Be("0", "the card is the frame");
        Declaration(".ms-daemon-folded > details", "border-top", section).Should().Contain("var(--ms-color-border)");
    }
}

using System.Text.RegularExpressions;

namespace DataStudio.Marten.Tests.Conventions;

/// <summary>
/// UX3-CHROME: the rail's folds, the front page's badges and the Kafka progress popover (D55), appended in cascade order (D26). A section
/// re-declares by source order, so a class it declares that an earlier rule already owns is changed by it everywhere it is used.
/// </summary>
public partial class StylesheetTests
{
    private const string Ux3ChromeHeader = "UX3-CHROME: the rail's folds, the front page's badges, the Kafka progress popover (D55)";

    private static string Ux3ChromeSection() => SectionOf(Ux3ChromeHeader);

    /// <summary>What needs attention is never folded away: a folded section's summary wears its entries' badges, and an open one leaves them to the entries.</summary>
    [Fact]
    public void A_folded_section_shows_its_badges_and_an_open_one_does_not()
    {
        string section = Ux3ChromeSection();

        Regex.IsMatch(section, @"(?m)^\.ms-rail-fold-badges\s*\{[^}]*margin-left:\s*auto", RegexOptions.None, TimeSpan.FromSeconds(5)).Should().BeTrue("the badges stand at the summary's end, before the chevron");
        Declaration(".ms-rail-fold[open] > .ms-rail-fold-summary .ms-rail-fold-badges", "display", section).Should().Be("none");
        section.Should().NotContain("aria-disabled", "the section of the page on screen folds like any other: the visitor's choice, stored");
        Regex.IsMatch(section, @"(?m)^\.ms-rail-fold-summary\s*\{[^}]*cursor:\s*pointer", RegexOptions.None, TimeSpan.FromSeconds(5)).Should().BeTrue("a summary is a control");
    }

    /// <summary>The 56 px rail keeps the fold: the summary is drawn (never hidden) and the heading text goes with the rail's own rule.</summary>
    [Fact]
    public void The_fold_is_still_drawn_on_the_narrow_rail()
    {
        string narrow = MediaBlock("max-width: 1024px", ".ms-rail-fold-summary");

        Declaration(".ms-rail-fold-summary", "justify-content", narrow).Should().Be("center");
        Declaration(".ms-rail-fold-name", "display", narrow).Should().Be("block", "the copy of the title that names the summary is clipped, not removed, on the 56 px rail");
        Declaration(".ms-rail-fold-name", "clip", narrow).Should().Contain("rect(0");
        Declaration(".ms-rail-fold-name", "display", Ux3ChromeSection().Split("@media (max-width: 1024px)")[0]).Should().Be("none", "at any other width the heading's own text is the name");
        narrow.Should().NotContain("display: none", "the fold is the only way into a section on the 56 px rail");
    }

    [Fact]
    public void The_progress_popover_is_anchored_and_bounded()
    {
        string section = Ux3ChromeSection();

        Declaration(".ms-k-progress-popover", "width", section).Should().Contain("100vw", "it never makes the page scroll sideways");
        Declaration(".ms-k-progress-popover", "max-height", section).Should().NotBeNullOrEmpty();
        Declaration(".ms-k-progress-popover", "overflow", section).Should().Be("auto");
        section.Should().Contain(".ms-k-progress-popover:popover-open");
        section.Should().Contain("anchor(right)");
    }
}

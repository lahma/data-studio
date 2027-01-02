namespace DataStudio.Marten.Tests.Conventions;

/// <summary>
/// UX3-POLISH-2: what the verification pass found (D55), appended in cascade order (D26). The section declares only classes that are new, so it restyles nothing an earlier
/// section owns and leaves every earlier rule as it was.
/// </summary>
public partial class StylesheetTests
{
    private const string Ux3Polish2Header = "UX3-POLISH-2: what the verification pass found (D55)";

    private static string Ux3Polish2Section() => SectionOf(Ux3Polish2Header);

    /// <summary>1/5: the list is drawn first in the markup, and the rail is placed in the left column wherever the grid has two columns; below the breakpoint no property reorders the one column.</summary>
    [Fact]
    public void The_rail_is_placed_in_the_left_column_where_there_are_two_and_nothing_reorders_the_one_column()
    {
        string section = Ux3Polish2Section();
        string media = AtRuleBlock("@media not all and (max-width: 900px)", ".ms-doc-rail-beside");

        Declaration(".ms-doc-rail-beside", "grid-column", media).Should().Be("1");
        Declaration(".ms-doc-rail-beside", "grid-row", media).Should().Be("1");
        Declaration(".ms-doc-main-lead", "grid-column", media).Should().Be("2");
        Declaration(".ms-doc-main-lead", "grid-row", media).Should().Be("1");

        // Outside that media query the two boxes declare nothing, and nowhere is there an order: the markup is the reading order (WCAG 1.3.2, 2.4.3).
        section.Replace(media, string.Empty, StringComparison.Ordinal).Should().NotContain("ms-doc-rail-beside {").And.NotContain("ms-doc-main-lead {");
        section.Should().NotContain("order:");
    }

    /// <summary>2/5: the chooser is one flex line with its own marker, and Search's scope is a two-column grid with the window in the second column, one column below 1100 px.</summary>
    [Fact]
    public void The_topic_chooser_is_one_flex_line_and_searchs_scope_is_a_grid_that_stacks_below_1100_px()
    {
        string stacked = MediaBlock("max-width: 1100px", ".ms-k-scope-grid");
        string whole = Ux3Polish2Section();
        int mediaStart = whole.IndexOf("@media (max-width: 1100px)", StringComparison.Ordinal);
        int mediaEnd = mediaStart + whole[mediaStart..].IndexOf('{', StringComparison.Ordinal);
        for (int depth = 0; mediaEnd < whole.Length; mediaEnd++)
        {
            depth += whole[mediaEnd] == '{' ? 1 : whole[mediaEnd] == '}' ? -1 : 0;
            if (depth == 0)
            {
                mediaEnd++;
                break;
            }
        }

        string section = whole.Remove(mediaStart, mediaEnd - mediaStart);

        Declaration(".ms-k-topics-fold > summary", "display", section).Should().Be("flex");
        Declaration(".ms-k-topics-fold > summary", "cursor", section).Should().Be("pointer");
        Declaration(".ms-k-topics-fold > summary::before", "content", section).Should().Be("\"\\25B8\" / \"\"");
        Declaration(".ms-k-topics-fold[open] > summary::before", "content", section).Should().Be("\"\\25BE\" / \"\"");
        Declaration(".ms-k-scope-grid", "display", section).Should().Be("grid");
        Declaration(".ms-k-scope-grid", "grid-template-columns", section).Should().Contain("1.4fr");
        Declaration(".ms-k-window-box", "grid-column", section).Should().Be("2");
        Declaration(".ms-k-window-box", "flex-wrap", section).Should().Be("wrap");
        Declaration(".ms-k-isolation-row", "display", section).Should().Be("inline-flex", "the option and its hint stand on one line");
        Declaration(".ms-k-topics-box.ms-k-topics-box", "padding-block", section).Should().Contain("var(--ms-space-xs)", "doubled to outweigh the form's own fieldset rule");

        Declaration(".ms-k-scope-grid", "grid-template-columns", stacked).Should().Be("minmax(0, 1fr)");
        Declaration(".ms-k-window-box", "grid-column", stacked).Should().Be("1");
    }

    /// <summary>4/5: a dotted name breaks at its dots, never inside a word.</summary>
    [Fact]
    public void A_setting_name_breaks_at_its_soft_breaks_and_not_inside_a_word()
    {
        string section = Ux3Polish2Section();

        Declaration(".ms-k-setting-name.ms-k-setting-name", "overflow-wrap", section).Should().Be("break-word");
        Declaration(".ms-k-setting-name.ms-k-setting-name", "word-break", section).Should().Be("normal");
    }
}

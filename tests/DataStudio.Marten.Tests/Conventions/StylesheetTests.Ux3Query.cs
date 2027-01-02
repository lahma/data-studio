namespace DataStudio.Marten.Tests.Conventions;

/// <summary>
/// UX3-QUERY: the Query page's section (D55). Markup tests see none of it: a rule that went missing is quiet - a Saved
/// panel that is never closed, a result that never fills the window.
/// </summary>
public partial class StylesheetTests
{
    private const string Ux3QueryHeader = "UX3-QUERY: the Query page as a workbench (D55)";

    private static string Ux3QuerySection() => SectionOf(Ux3QueryHeader);

    [Fact]
    public void The_closed_saved_panel_is_not_displayed_whatever_else_says()
    {
        Declaration(".ms-query-side[hidden]", "display", Ux3QuerySection()).Should().Be("none");
    }

    [Fact]
    public void The_workbenchs_result_zone_is_the_query_container_of_the_refusal_rule_and_the_result_panel_is_not_a_box_of_its_own_height()
    {
        string section = Ux3QuerySection();

        Declaration(".ms-query-workbench > .ms-workbench-result", "container", section).Should().Be("ms-query-status / inline-size");
        Declaration(".ms-query-result-panel", "max-height", section).Should().Be("none");
        Declaration(".ms-query-result-panel", "overflow", section).Should().Be("visible");
    }

    /// <summary>
    /// UX3-QUERY-CLEANUP, D26: the editor's old toolbar shape and the stats strip are gone from the markup, and so are their rules. A class
    /// is matched as a whole token, so <c>.ms-query-status-text</c> is not <c>.ms-query-stat</c>.
    /// </summary>
    [Theory]
    [InlineData("ms-query-editor-toolbar")]
    [InlineData("ms-query-editor-hint")]
    [InlineData("ms-query-kbd")]
    [InlineData("ms-query-editor-status")]
    [InlineData("ms-query-editor-ok")]
    [InlineData("ms-query-stats")]
    [InlineData("ms-query-stats-summary")]
    [InlineData("ms-query-stat")]
    [InlineData("ms-query-stat-label")]
    [InlineData("ms-query-stat-value")]
    public void A_rule_of_the_old_editor_toolbar_or_the_stats_strip_does_not_come_back(string className)
    {
        string css = File.ReadAllText(RepositoryRoot.Combine("src", "DataStudio", "wwwroot", "css", "studio.css"));

        System.Text.RegularExpressions.Regex.IsMatch(css, @"\." + System.Text.RegularExpressions.Regex.Escape(className) + @"(?![\w-])")
            .Should().BeFalse("." + className + " has no markup that draws it");
    }
}

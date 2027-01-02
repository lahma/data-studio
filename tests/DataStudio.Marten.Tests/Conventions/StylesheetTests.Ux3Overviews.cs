using System.Text.RegularExpressions;

namespace DataStudio.Marten.Tests.Conventions;

/// <summary>
/// UX3-OVERVIEWS: the overviews' section (D55). It declares only classes of its own (<c>ms-ovw-</c>): the shared parts keep their rules, and the
/// tile rules the overviews used to draw (<c>.ms-stat-link</c>, <c>.ms-overview-tiles</c>) are gone because nothing draws them.
/// </summary>
public partial class StylesheetTests
{
    private const string Ux3OverviewsHeader = "UX3-OVERVIEWS: the overviews as monitors (D55)";

    private static string Ux3OverviewsSection() => SectionOf(Ux3OverviewsHeader);

    /// <summary>The tiles the overviews drew are gone with their rules: nothing draws <c>.ms-stat-link</c> or <c>.ms-overview-tiles</c> any more.</summary>
    [Fact]
    public void The_old_tile_rules_are_deleted_because_nothing_draws_them()
    {
        string css = Css.Value;

        css.Should().NotContain(".ms-stat-link");
        css.Should().NotContain(".ms-overview-tiles");
    }

    /// <summary>
    /// A heading directly inside a <c>section.ms-section</c> is drawn by <c>.ms-section &gt; h2</c> (small, upper-case, grey, over a rule). The heading of a section with a hint beside it is
    /// not a direct child of its section, so the section's rule never reaches it: the wrapper and the heading inside it declare the same properties, or the main content's own heading is
    /// the one that does not match the headings of its page (the second review's finding, after a first review had asked for the opposite).
    /// </summary>
    [Fact]
    public void The_heading_inside_the_wrapper_is_drawn_as_a_sections_heading_is()
    {
        string house = Regex.Match(Css.Value, @"(?m)^\.ms-section > h2\s*\{(?<body>[^}]*)\}", RegexOptions.None, TimeSpan.FromSeconds(5)).Groups["body"].Value;
        house.Should().NotBeEmpty("the house style of a section's heading is there to compare with");

        string section = Ux3OverviewsSection();
        string heading = RuleBody(section, ".ms-ovw-region-head > h2");
        string wrapper = RuleBody(section, ".ms-ovw-region-head");

        foreach (string property in new[] { "font-size", "font-weight", "color" })
        {
            Declared(heading, property).Should().Be(Declared(house, property), $"the heading's '{property}' is the one `.ms-section > h2` draws");
        }

        // Sentence case, in both (UX3-LOOK): neither declares a transform or a letter spacing.
        house.Should().NotContain("text-transform").And.NotContain("letter-spacing");
        heading.Should().NotContain("text-transform").And.NotContain("letter-spacing");

        Declared(wrapper, "padding-bottom").Should().Be(Declared(house, "padding-bottom"));
        Declared(wrapper, "border-bottom").Should().Be(Declared(house, "border-bottom"));
        Declared(wrapper, "margin").Should().Be(Declared(house, "margin"), "the wrapper spaces the heading as the section's rule does");

        // And the markup puts a heading there that the section's own rule would otherwise miss.
        string kit = File.ReadAllText(RepositoryRoot.Combine("src", "DataStudio.JasperFx", "Components", "Pages", "Overview.razor"));
        string postgres = File.ReadAllText(RepositoryRoot.Combine("src", "DataStudio.Postgres", "Components", "Pages", "PostgresOverview.razor"));
        Regex.IsMatch(kit, @"ms-ovw-region-head"">\s*<h2 class=""ms-section-title""", RegexOptions.None, TimeSpan.FromSeconds(5)).Should().BeTrue();
        Regex.IsMatch(postgres, @"ms-ovw-region-head"">\s*<h2 class=""ms-section-title""", RegexOptions.None, TimeSpan.FromSeconds(5)).Should().BeTrue();
    }

    private static string RuleBody(string css, string selector) =>
        Regex.Match(css, @"(?m)^" + Regex.Escape(selector) + @"\s*\{(?<body>[^}]*)\}", RegexOptions.None, TimeSpan.FromSeconds(5)).Groups["body"].Value;

    private static string Declared(string body, string property) =>
        Regex.Match(body, @"(?<![-\w])" + Regex.Escape(property) + @"\s*:\s*(?<value>[^;]+);", RegexOptions.None, TimeSpan.FromSeconds(5)).Groups["value"].Value.Trim();

    /// <summary>The hint's note is no longer a class of its own: its text size and margins were the only thing that made it unlike every other hint.</summary>
    [Fact]
    public void The_streams_note_has_no_rule_of_its_own()
    {
        Css.Value.Should().NotContain(".ms-overview-streams-note");
    }
}

using System.Text.RegularExpressions;

namespace DataStudio.Marten.Tests.Conventions;

/// <summary>
/// What every section of the shell's 3.0 look holds (D26): it stands once, in its place, under classes of the studio's own, with the tokens' colours. A new section adds its banner to
/// <see cref="SectionsInOrder" />, and a partial of its own only for what nothing here says.
/// </summary>
public partial class StylesheetTests
{
    // The sections nothing but the facts below is said of, so that they have no partial.
    private const string Ux3DetailDbHeader = "UX3-DETAIL-DB: the Row and Table pages as details (D55)";
    private const string Ux3ConnectionHeader = "UX3-CONNECTION: the Connection pages and Relationships (D55)";
    private const string Ux3PgMonitorsAHeader = "UX3-PG-MONITORS-A: Sessions, Statements, Server and Replication as monitors (D55)";

    /// <summary>The sections in the order the stylesheet has them: a later one wins by source order.</summary>
    private static readonly string[] SectionsInOrder =
    [
        Ux3KitHeader,
        Ux3QueryHeader,
        Ux3LinqHeader,
        Ux3PlanHeader,
        Ux3JsonPreviewHeader,
        Ux3QueryRowsHeader,
        Ux3PartsHeader,
        Ux3DetailDbHeader,
        Ux3DetailStoreHeader,
        Ux3DetailKafkaHeader,
        Ux3ListsStoreHeader,
        Ux3HealthHeader,
        Ux3OverviewsHeader,
        Ux3ConnectionHeader,
        Ux3ProjectionsHeader,
        Ux3ListsBHeader,
        Ux3PgMonitorsAHeader,
        Ux3PgMonitorsBHeader,
        Ux3StoreReportsHeader,
        Ux3ChromeHeader,
        Ux3PolishHeader,
        Ux3Polish2Header,
        Ux3FinalHeader,
        Ux3LookHeader,
    ];

    /// <summary>The sections that declare only classes of their own, so that no earlier rule changes by them.</summary>
    public static TheoryData<string> SectionsOfNewClasses => new()
    {
        Ux3JsonPreviewHeader,
        Ux3PartsHeader,
        Ux3ListsStoreHeader,
        Ux3HealthHeader,
        Ux3OverviewsHeader,
        Ux3ProjectionsHeader,
        Ux3ListsBHeader,
        Ux3PgMonitorsBHeader,
        Ux3StoreReportsHeader,
        Ux3ChromeHeader,
        Ux3Polish2Header,
    };

    /// <summary>The sections that style the shell's parts inside a root of their own.</summary>
    public static TheoryData<string> SectionsUnderARootOfTheirOwn => new()
    {
        Ux3DetailDbHeader,
        Ux3ConnectionHeader,
        Ux3PgMonitorsAHeader,
    };

    public static TheoryData<string> Sections => new(SectionsInOrder);

    /// <summary>What a banner's section declares, without its comments.</summary>
    private static string SectionOf(string header)
    {
        string css = File.ReadAllText(RepositoryRoot.Combine(StylesheetPath.Split('/')));
        int start = css.IndexOf("/* ===== " + header, StringComparison.Ordinal);
        start.Should().BeGreaterThanOrEqualTo(0, "the section '{0}' is there", header);

        int end = css.IndexOf("*/", start, StringComparison.Ordinal) + 2;
        int next = css.IndexOf("\n/* =====", end, StringComparison.Ordinal);

        return CommentExpression().Replace(next < 0 ? css[end..] : css[end..next], string.Empty);
    }

    /// <summary>What the stylesheet declares before a banner, without its comments.</summary>
    private static string BeforeSection(string header)
    {
        string css = File.ReadAllText(RepositoryRoot.Combine(StylesheetPath.Split('/')));
        return CommentExpression().Replace(css[..css.IndexOf("/* ===== " + header, StringComparison.Ordinal)], string.Empty);
    }

    [Fact]
    public void Each_section_is_appended_once_and_they_stand_in_this_order()
    {
        string css = File.ReadAllText(RepositoryRoot.Combine(StylesheetPath.Split('/')));

        foreach (string header in SectionsInOrder)
        {
            css.Split("/* ===== " + header + " ===== */").Length.Should().Be(2, "'{0}' is appended once", header);
        }

        SectionsInOrder.Should().BeInAscendingOrder(
            Comparer<string>.Create((x, y) => css.IndexOf("/* ===== " + x, StringComparison.Ordinal).CompareTo(css.IndexOf("/* ===== " + y, StringComparison.Ordinal))),
            "D26: a section is appended, so a later one wins by source order");
    }

    [Theory]
    [MemberData(nameof(Sections))]
    public void Every_selector_of_a_section_is_prefixed_and_no_colour_is_a_literal(string header)
    {
        string section = SectionOf(header);

        List<string> selectors = [.. AllSelectors(section).Where(static x => x.Length > 0)];
        selectors.Should().NotBeEmpty().And.OnlyContain(static x => x.StartsWith(".ms-", StringComparison.Ordinal), "every class is ms- prefixed (hard rule 3)");
        Regex.IsMatch(section, "#[0-9a-fA-F]{3,8}\\b").Should().BeFalse("colours come from the tokens");

        // The kit's own :has() is the one exception.
        section.Contains(":has(", StringComparison.Ordinal).Should().Be(header == Ux3KitHeader);
    }

    [Theory]
    [MemberData(nameof(SectionsOfNewClasses))]
    public void No_class_such_a_section_declares_is_declared_anywhere_earlier_in_the_file(string header) =>
        NoneIsDeclaredBefore(header, Regex.Matches(SectionOf(header), @"\.(?<name>ms-[A-Za-z0-9_-]+)", RegexOptions.None, TimeSpan.FromSeconds(5)));

    [Theory]
    [MemberData(nameof(SectionsUnderARootOfTheirOwn))]
    public void Every_selector_of_such_a_section_is_rooted_at_a_class_that_is_declared_nowhere_earlier_in_the_file(string header) =>
        NoneIsDeclaredBefore(header, AllSelectors(SectionOf(header)).Where(static x => x.Length > 0)
            .Select(static x => Regex.Match(x, @"^\.(?<name>ms-[A-Za-z0-9_-]+)", RegexOptions.None, TimeSpan.FromSeconds(5))));

    private static void NoneIsDeclaredBefore(string header, IEnumerable<Match> classes)
    {
        string earlier = BeforeSection(header);
        string[] names = [.. classes.Select(static x => x.Groups["name"].Value).Distinct()];
        names.Should().NotBeEmpty().And.OnlyContain(static x => x.Length > 0);

        foreach (string name in names)
        {
            Regex.IsMatch(earlier, @"\." + Regex.Escape(name) + @"(?![A-Za-z0-9_-])", RegexOptions.None, TimeSpan.FromSeconds(5))
                .Should().BeFalse($"'.{name}' is declared before this section; the section would change it everywhere it is used");
        }
    }

    /// <summary>
    /// A rule outlives the markup it styled without anybody seeing it, so a class the stylesheet declares has to be written in a component, a class or the script: whole, or by
    /// the part before the word a tone or a state ends it with (<c>ms-verdict-</c>).
    /// </summary>
    [Fact]
    public void Every_class_the_stylesheet_declares_is_one_the_studio_writes()
    {
        HashSet<string> written = [.. Directory.EnumerateFiles(RepositoryRoot.Combine("src"), "*", SearchOption.AllDirectories)
            .Where(static x => Path.GetExtension(x) is ".razor" or ".cs" or ".js")
            .Where(static x => !x.Split(Path.DirectorySeparatorChar).Any(static part => part is "bin" or "obj"))
            .SelectMany(static x => WrittenClass().Matches(File.ReadAllText(x)).Select(static match => match.Value))];
        string[] begun = [.. written.Where(static x => x.EndsWith('-'))];

        DeclaredClass().Matches(Css.Value).Select(static x => x.Groups["name"].Value).Distinct()
            .Where(x => !written.Contains(x) && !begun.Any(part => x.StartsWith(part, StringComparison.Ordinal)))
            .Should().BeEmpty("no component draws them: delete their rules");
    }

    // Not "data-ms-dialog-focus", which is an attribute.
    [GeneratedRegex(@"(?<![\w-])ms-[A-Za-z0-9_-]+", RegexOptions.None, 5000)]
    private static partial Regex WrittenClass();

    [GeneratedRegex(@"\.(?<name>ms-[A-Za-z0-9_-]+)", RegexOptions.None, 5000)]
    private static partial Regex DeclaredClass();
}

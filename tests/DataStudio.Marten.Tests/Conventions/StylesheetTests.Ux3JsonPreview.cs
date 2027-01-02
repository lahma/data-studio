using System.Text.RegularExpressions;

namespace DataStudio.Marten.Tests.Conventions;

/// <summary>
/// UX3-JSON-PREVIEW: the collapsed-node preview's section (D55). A section re-declares by source order, so a class
/// it declares that an earlier rule already owns is changed by it everywhere: the first draft's <c>.ms-json-preview</c> was the Documents
/// list's own cap on a viewer, and the later rule took its scrollbar away.
/// </summary>
public partial class StylesheetTests
{
    private const string Ux3JsonPreviewHeader = "UX3-JSON-PREVIEW: a collapsed JSON node says what is in it (D55)";

    private static string Ux3JsonPreviewSection() => SectionOf(Ux3JsonPreviewHeader);

    [Fact]
    public void The_peek_is_one_line_cut_by_the_rows_edge_and_the_count_and_badge_never_shrink()
    {
        string section = Ux3JsonPreviewSection();

        Declaration(".ms-json-peek", "white-space", section).Should().Be("nowrap");
        Declaration(".ms-json-peek", "overflow", section).Should().Be("hidden");
        Declaration(".ms-json-peek", "text-overflow", section).Should().Be("ellipsis");
        Declaration(".ms-json-peek", "min-width", section).Should().Be("0");
        Declaration(".ms-json-count-peek", "flex", section).Should().Be("none");
        Declaration(".ms-json-badge-peek", "flex", section).Should().Be("none");
        Declaration(".ms-json-count-peek", "white-space", section).Should().Be("nowrap");
    }

    [Fact]
    public void The_documents_lists_own_preview_cap_is_untouched()
    {
        string css = Css.Value;

        Regex.Matches(css, @"(?m)^\.ms-json-preview\s*\{", RegexOptions.None, TimeSpan.FromSeconds(5)).Should().HaveCount(1, "declared once");
        Declaration(".ms-json-preview", "max-height").Should().Be("240px");
        Declaration(".ms-json-preview", "overflow").Should().Be("auto");
        Ux3JsonPreviewSection().Should().NotContain(".ms-json-preview");
    }
}

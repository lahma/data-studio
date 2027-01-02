namespace DataStudio.Marten.Tests.Conventions;

/// <summary>UX3-PG-MONITORS-B: the Storage, Maintenance and SQLite Storage pages' section (D55).</summary>
public partial class StylesheetTests
{
    private const string Ux3PgMonitorsBHeader = "UX3-PG-MONITORS-B: the Storage, Maintenance and SQLite Storage pages are monitors (D55)";

    [Fact]
    public void The_monitors_section_writes_no_text_in_the_muted_grey() =>
        SectionOf(Ux3PgMonitorsBHeader).Should().NotContain("--ms-color-text-muted", "the muted grey is under 4.5:1 on the surface");
}

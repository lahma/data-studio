using Microsoft.Playwright;

namespace DataStudio.Postgres.Integration.Tests.Browser;

/// <summary>The Postgres sample's overview as a monitor (<see cref="OverviewAnatomy" />).</summary>
[Collection(BrowserSuite.Name)]
public class OverviewAnatomyScenarioTests(BrowserSuiteFixture fixture)
{
    private Task RunAsync(string name, Func<StudioPage, Task> body) =>
        BrowserScenario.RunAsync(fixture.Browser, name, fixture.Host, "admin", body);

    private async Task OpenAsync(StudioPage studio)
    {
        await studio.GoAsync(fixture.Host.StudioUrl("postgres"));
        await studio.Page.WaitForFunctionAsync(
            "() => document.querySelectorAll('.ms-pg-overview-table tbody tr').length > 0 && document.querySelectorAll('.ms-fact-value').length >= 5",
            null,
            new PageWaitForFunctionOptions { Timeout = 30_000 });
    }

    [BrowserFact]
    public Task The_Postgres_overview_leads_with_its_main_content_within_300_px_at_1440_and_does_not_scroll_sideways() =>
        RunAsync("overview-anatomy", async studio =>
        {
            await OverviewAnatomy.LeadsWithItsMainContentAsync(studio, "the Postgres overview", () => OpenAsync(studio));

            (await studio.Page.Locator(".ms-stat-tile").CountAsync()).Should().Be(2, "the row of what needs attention holds the connections and the health");
        });

    [BrowserFact]
    public Task The_Postgres_overviews_longest_fact_stays_on_its_line_at_375_px_and_a_wrapped_row_starts_with_no_dot() =>
        RunAsync("overview-facts-narrow", studio => OverviewAnatomy.FactsStayOnTheirLineAsync(studio, "the Postgres overview", () => OpenAsync(studio)));
}

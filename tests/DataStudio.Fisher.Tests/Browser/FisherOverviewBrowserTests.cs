using Microsoft.Playwright;

namespace DataStudio.Fisher.Tests.Browser;

/// <summary>
/// The front page, the Fisher rail and the store kit's overview pages (Overview, Stores, Tenants, Configuration) in Chromium, as <c>admin</c> over the sample's own throwaway folder. Every
/// scenario ends with the page clean (no console message, no failed request) and saying no Postgres, Marten, <c>jsonb</c>, <c>GIN</c> or <c>uuid</c>.
/// </summary>
[Collection(FisherBrowserSuite.Name)]
public sealed class FisherOverviewBrowserTests(BrowserSuiteFixture fixture) : FisherBrowserTests(fixture)
{
    private static readonly string[] Rail =
    [
        "Overview", "Stores", "Tenants", "Documents", "Query", "Tables", "Connection", "Relationships", "Storage", "Schema", "Streams", "Feed", "Event types", "Event flow",
        "Dead letters", "Health", "Projections", "Configuration", "Activity",
    ];

    [BrowserFact]
    public async Task The_front_page_sends_a_visitor_to_the_Fisher_home_and_the_rail_lists_every_page()
    {
        await AdminAsync("fisher-front-page", async studio =>
        {
            await studio.GoAsync(studio.Host.StudioUrl());
            await studio.Page.WaitForURLAsync(x => x.Contains("/studio/fisher", StringComparison.Ordinal), new PageWaitForURLOptions { Timeout = Timeout });
            await ShowsAsync(Content(studio), "Overview");

            (await RailAsync(studio)).Should().Contain(Rail, "the Fisher rail is the store kit's pages, the SQLite module's database pages and the shell's Activity");
        });
    }

    [BrowserFact]
    public async Task Overview_names_the_store_once_and_draws_no_server_or_port()
    {
        await AdminAsync("fisher-overview", async studio =>
        {
            await OpenAsync(studio, string.Empty);

            ILocator store = studio.Page.Locator("section.ms-overview-store[data-store='default']");
            await VisibleAsync(store);
            await ShowsAsync(store.Locator("h2.ms-section-title"), "Default");
            (await store.Locator("h2.ms-section-title").InnerTextAsync()).Trim().Should().NotContainEquivalentOf("default default", "the store's name is said once");

            await ShowsAsync(Content(studio), "streams");
            await ShowsAsync(Content(studio), "events");
            await ShowsAsync(Content(studio), "Projection health");
            await ShowsAsync(Content(studio), "Latest events");

            string text = await Content(studio).InnerTextAsync();
            text.Should().NotMatchRegex(@"(?i)\b(server|port)\b", "a SQLite file has no server and no port");
            text.Should().Contain("orders.db");
        });
    }

    [BrowserFact]
    public async Task Stores_lists_both_stores_and_the_tenant_files_of_the_second()
    {
        await AdminAsync("fisher-stores", async studio =>
        {
            await OpenAsync(studio, "stores");
            await ShowsAsync(Content(studio), "Tenants in one database, in shared tables");
            await ShowsAsync(Content(studio), "A database per tenant, configured");
            await ShowsAsync(Content(studio), "orders.db");
            await ShowsAsync(Content(studio), "north.db");
            await ShowsAsync(Content(studio), "south.db");
            await ShowsAsync(Content(studio), "west.db");
        });
    }

    [BrowserFact]
    public async Task Tenants_lists_the_tenants_of_the_primary_store_in_shared_tables()
    {
        await AdminAsync("fisher-tenants", async studio =>
        {
            await OpenAsync(studio, "tenants");
            ILocator rows = studio.Page.Locator("table.ms-table tbody tr.ms-table-row");
            await Assertions.Expect(rows.Filter(new LocatorFilterOptions { HasText = "acme" })).ToHaveCountAsync(1, new LocatorAssertionsToHaveCountOptions { Timeout = Timeout });
            await ShowsAsync(rows.Filter(new LocatorFilterOptions { HasText = "acme" }), "Shared tables");
            await ShowsAsync(rows.Filter(new LocatorFilterOptions { HasText = "globex" }), "Shared tables");
        });
    }

    [BrowserFact]
    public async Task Configuration_counts_the_five_projections_and_says_the_async_mode_is_Solo()
    {
        await AdminAsync("fisher-config", async studio =>
        {
            await OpenAsync(studio, "config");
            await ShowsAsync(Content(studio), "9 event types, 5 projections");

            await ShowsAsync(Content(studio), "Async mode");
            await ShowsAsync(Content(studio), "Solo");
            (await Content(studio).InnerTextAsync()).Should().NotContain("Disabled", "the daemon runs in Solo mode");

            await ShowsAsync(Content(studio), "StoreOptions.AutoCreateSchemaObjects");
        });
    }

    // -----------------------------------------------------------------------------------------------------------------------
    // UX3-OVERVIEWS (D55): the Fisher overview as a monitor
    // -----------------------------------------------------------------------------------------------------------------------

    [BrowserFact]
    public Task The_Fisher_overview_leads_with_its_main_content_within_300_px_at_1440_and_does_not_scroll_sideways() =>
        AdminAsync("overview-anatomy", studio => OverviewAnatomy.LeadsWithItsMainContentAsync(studio, "the Fisher overview", () => OpenOverviewAsync(studio)));

    [BrowserFact]
    public Task The_Fisher_overviews_longest_fact_stays_on_its_line_at_375_px_and_a_wrapped_row_starts_with_no_dot() =>
        AdminAsync("overview-facts-narrow", studio => OverviewAnatomy.FactsStayOnTheirLineAsync(studio, "the Fisher overview", () => OpenOverviewAsync(studio)));

    private static async Task OpenOverviewAsync(StudioPage studio)
    {
        await OpenAsync(studio, string.Empty);
        await studio.Page.WaitForFunctionAsync("() => [...document.querySelectorAll('.ms-fact-label')].some(x => /^databases?$/.test(x.textContent.trim()))", null, new PageWaitForFunctionOptions { Timeout = 30_000 });
    }
}

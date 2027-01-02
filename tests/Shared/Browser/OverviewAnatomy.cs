using System.Text.Json;

using Microsoft.Playwright;

namespace DataStudio.Tests.Browser;

/// <summary>
/// UX3-OVERVIEWS (D55) in a real browser, for every sample's overview: it is a monitor, its main content starts within 300 px of the top, and its facts stay on their line.
/// </summary>
internal static class OverviewAnatomy
{
    /// <summary>The main content's top, the document's height and sideways scroll, and each fact against its line.</summary>
    private const string Measure =
        """
        () => {
            const main = document.querySelector('[data-ms-main]');
            const lines = [...document.querySelectorAll('.ms-fact-line')];
            const facts = lines.flatMap(line => {
                const box = line.getBoundingClientRect();
                const items = [...line.querySelectorAll('.ms-fact')].map(f => ({ f, r: f.getBoundingClientRect() }));
                const rowStart = Math.min(...items.map(x => x.r.left));
                return items.map(({ f, r }) => ({
                    text: f.textContent.trim().replace(/\s+/g, ' '),
                    overflow: r.right - box.right,
                    startsRow: Math.abs(r.left - rowStart) < 1,
                    dotLeftOfLine: (r.left + parseFloat(getComputedStyle(f, '::before').left)) - box.left,
                }));
            });
            return {
                mainTop: main === null ? -1 : main.getBoundingClientRect().top,
                mains: [...document.querySelectorAll('[data-ms-main]')].filter(e => e.checkVisibility()).length,
                documentHeight: document.documentElement.scrollHeight,
                documentOverflow: document.documentElement.scrollWidth - document.documentElement.clientWidth,
                tileTops: [...document.querySelectorAll('.ms-stat-tile')].map(t => t.getBoundingClientRect().top),
                facts,
            };
        }
        """;

    private static readonly LocatorWaitForOptions Visible = new() { Timeout = 30_000 };

    /// <summary>At 1440 px the one main content starts within 300 px of the top under one row of tiles, and at 390 px the document does not scroll sideways.</summary>
    /// <param name="studio">The page to walk.</param>
    /// <param name="overview">The overview as a failure names it.</param>
    /// <param name="open">Opens the overview and waits for the facts it is measured with.</param>
    public static async Task LeadsWithItsMainContentAsync(StudioPage studio, string overview, Func<Task> open)
    {
        IPage page = studio.Page;
        await page.SetViewportSizeAsync(1440, 900);
        await open();
        await page.Locator("[data-ms-main]").First.WaitForAsync(Visible);

        JsonElement wide = await page.EvaluateAsync<JsonElement>(Measure);
        double top = wide.GetProperty("mainTop").GetDouble();
        double[] tileTops = [.. wide.GetProperty("tileTops").EnumerateArray().Select(static x => x.GetDouble())];
        Write($"{overview} at 1440x900: main content top {top:0.#} px, document height {wide.GetProperty("documentHeight").GetDouble():0.#} px, tile tops {string.Join(", ", tileTops.Select(static x => $"{x:0.#}"))}");

        top.Should().BeInRange(0, 300, "the main content starts within 300 px of the top");
        wide.GetProperty("mains").GetInt32().Should().Be(1, "one main content");

        // The row of what needs attention is one row of links above the facts: every tile has the same top, and no tile is a card.
        tileTops.Should().OnlyContain(x => Math.Abs(x - tileTops[0]) < 0.5, "every tile of the row of what needs attention has the same top");
        (await page.Locator(".ms-stat-card, .ms-stat-link").CountAsync()).Should().Be(0);

        await page.SetViewportSizeAsync(390, 900);
        await page.WaitForFunctionAsync("() => document.documentElement.clientWidth <= 390", null, new PageWaitForFunctionOptions { Timeout = 30_000 });

        JsonElement narrow = await page.EvaluateAsync<JsonElement>(Measure);
        narrow.GetProperty("documentOverflow").GetDouble().Should().BeLessThanOrEqualTo(0, "the document does not scroll sideways at 390 px");

        studio.AssertClean(overview);
    }

    /// <summary>At 375 px every fact ends inside its line, and a wrapped row starts with no dot.</summary>
    /// <param name="studio">The page to walk.</param>
    /// <param name="overview">The overview as a failure names it.</param>
    /// <param name="open">Opens the overview and waits for the facts it is measured with.</param>
    public static async Task FactsStayOnTheirLineAsync(StudioPage studio, string overview, Func<Task> open)
    {
        IPage page = studio.Page;
        await page.SetViewportSizeAsync(375, 800);
        await open();
        await page.Locator("[data-ms-main]").First.WaitForAsync(Visible);

        JsonElement measured = await page.EvaluateAsync<JsonElement>(Measure);
        JsonElement[] facts = [.. measured.GetProperty("facts").EnumerateArray()];
        facts.Should().NotBeEmpty();

        JsonElement longest = facts.OrderByDescending(static x => x.GetProperty("text").GetString()!.Length).First();
        Write($"{overview} at 375 px: {facts.Length} facts, the longest \"{longest.GetProperty("text").GetString()}\" overflows its line by {longest.GetProperty("overflow").GetDouble():0.#} px");

        foreach (JsonElement fact in facts)
        {
            string text = fact.GetProperty("text").GetString()!;
            fact.GetProperty("overflow").GetDouble().Should().BeLessThanOrEqualTo(0.5, $"the fact \"{text}\" ends inside its line");

            if (fact.GetProperty("startsRow").GetBoolean())
            {
                fact.GetProperty("dotLeftOfLine").GetDouble().Should().BeLessThanOrEqualTo(0.5, $"the dot before \"{text}\", which starts a row, is outside the line's box where it is clipped");
            }
        }

        measured.GetProperty("documentOverflow").GetDouble().Should().BeLessThanOrEqualTo(0, "the document does not scroll sideways at 375 px");
        studio.AssertClean(overview + " at 375 px");
    }

    private static void Write(FormattableString line) =>
        TestContext.Current.TestOutputHelper?.WriteLine(FormattableString.Invariant(line));
}

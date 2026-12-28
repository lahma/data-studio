using System.Globalization;

using DataStudio.Wolverine.Services;

namespace DataStudio.Wolverine.Tests.Services;

/// <summary>The public link to a filtered Dead letter queue (#320): what a host sets is what the page reads from the address, and a value the page would not keep is refused.</summary>
public class WolverineDeadLetterLinkTests
{
    private const string Store = "wolverinedb://postgresql/db.example.com/orders/wolverine";
    private const string Base = "https://app.example.com/studio/";

    [Fact]
    public void Every_property_is_read_back_from_the_address_as_the_same_value()
    {
        WolverineDeadLetterLink link = new()
        {
            FailureGroup = "Orders.PaymentException#a1 & b=2/3?x+y %41",
            MessageType = "Orders.Command`1[[Orders.A+B, Orders]] & #ü",
            From = new DateTimeOffset(2026, 12, 1, 8, 30, 15, TimeSpan.Zero),
            To = new DateTimeOffset(2026, 12, 2, 8, 30, 0, TimeSpan.Zero),
        };

        string path = link.GetStudioPath();

        path.Should().StartWith("wolverine/dead-letters?");
        WolverineDeadLetterFilter.FromAddress(Base + path).Should().Be(new WolverineDeadLetterFilter { FailureGroup = link.FailureGroup, MessageType = link.MessageType, From = link.From, To = link.To });
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(Store, null)]
    [InlineData(Store, "acme & sons/1")]
    [InlineData(Store, "*DEFAULT*")]
    [InlineData("", "")]
    public void With_no_property_set_it_is_the_path_of_the_page(string? store, string? tenant) =>
        new WolverineDeadLetterLink().GetStudioPath(store, tenant).Should().Be(WolverinePage.DeadLetters.GetStudioPath(store, tenant));

    [Fact]
    public void A_store_and_a_tenant_travel_with_the_filters()
    {
        const string tenant = "acme & sons/1";

        string uri = Base + new WolverineDeadLetterLink { FailureGroup = "g" }.GetStudioPath(Store, tenant);

        WolverineAddress.Get(uri, WolverineAddress.StoreParameter).Should().Be(Store);
        WolverineAddress.Get(uri, WolverineAddress.TenantParameter).Should().Be(tenant);
        WolverineDeadLetterFilter.FromAddress(uri).Should().Be(new WolverineDeadLetterFilter { FailureGroup = "g" });
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    [InlineData(" Secret.Value")]
    [InlineData("Secret.Value ")]
    [InlineData("\u00a0Secret.Value")]
    [InlineData("Secret.Value\n")]
    public void A_text_the_page_would_drop_or_trim_is_refused_where_it_is_set(string value) => AssertRefused(value);

    [Fact]
    public void A_text_over_the_bound_is_refused_and_one_at_the_bound_is_kept()
    {
        AssertRefused("Secret" + new string('x', WolverineDeadLetterFilter.MaxTextLength - 5));

        string longest = new('x', WolverineDeadLetterFilter.MaxTextLength);
        WolverineDeadLetterLink link = new() { FailureGroup = longest, MessageType = longest };

        longest.Should().HaveLength(512);
        WolverineDeadLetterFilter.FromAddress(Base + link.GetStudioPath()).Should().Be(new WolverineDeadLetterFilter { FailureGroup = longest, MessageType = longest });
    }

    [Fact]
    public void Null_is_no_filter()
    {
        WolverineDeadLetterLink link = new() { FailureGroup = "g", MessageType = "T" };

        (link with { FailureGroup = null, MessageType = null }).GetStudioPath().Should().Be(WolverinePage.DeadLetters.GetStudioPath());
    }

    [Fact]
    public void A_range_whose_start_is_later_than_its_end_gives_no_path_and_one_instant_is_a_range()
    {
        DateTimeOffset at = new(2026, 12, 1, 8, 30, 0, TimeSpan.Zero);

        Action reversed = () => new WolverineDeadLetterLink { From = at.AddTicks(1), To = at }.GetStudioPath();

        reversed.Should().Throw<InvalidOperationException>().WithMessage(WolverineText.LinkRangeReversed);
        string uri = Base + new WolverineDeadLetterLink { From = at, To = at.ToOffset(TimeSpan.FromHours(3)) }.GetStudioPath();
        WolverineDeadLetterFilter.FromAddress(uri).Should().Be(new WolverineDeadLetterFilter { From = at, To = at });
    }

    [Theory]
    [InlineData("2026-12-01T10:05:00+00:00", "2026-12-01T10:05Z")]
    [InlineData("2026-12-01T12:05:00+02:00", "2026-12-01T10:05Z")]
    [InlineData("2026-12-01T10:05:45+00:00", "2026-12-01T10:05:45Z")]
    [InlineData("2026-12-01T10:05:00.5000000+00:00", "2026-12-01T10:05:00.5Z")]
    [InlineData("2026-12-01T10:05:45.1234567+00:00", "2026-12-01T10:05:45.1234567Z")]
    [InlineData("2026-12-01T15:50:45.2500000+05:45", "2026-12-01T10:05:45.25Z")]
    [InlineData("9999-12-31T23:59:59.9999999+00:00", "9999-12-31T23:59:59.9999999Z")]
    public void A_time_is_written_exactly_and_read_back_as_the_same_instant(string given, string written)
    {
        DateTimeOffset time = DateTimeOffset.Parse(given, CultureInfo.InvariantCulture);

        string uri = Base + new WolverineDeadLetterLink { From = time, To = time }.GetStudioPath();

        WolverineAddress.Get(uri, WolverineDeadLetterFilter.FromParameter).Should().Be(written);
        WolverineAddress.Get(uri, WolverineDeadLetterFilter.ToParameter).Should().Be(written);
        WolverineDeadLetterFilter.FromAddress(uri).Should().Be(new WolverineDeadLetterFilter { From = time, To = time });
    }

    private static void AssertRefused(string value)
    {
        Action group = () => _ = new WolverineDeadLetterLink { FailureGroup = value };
        Action type = () => _ = new WolverineDeadLetterLink { MessageType = value };
        Action changed = () => _ = new WolverineDeadLetterLink() with { MessageType = value };

        foreach ((Action act, string property) in new[] { (group, "FailureGroup"), (type, "MessageType"), (changed, "MessageType") })
        {
            ArgumentException refused = act.Should().ThrowExactly<ArgumentException>().Which;

            refused.ParamName.Should().Be(property);
            refused.Message.Should().StartWith(WolverineText.LinkTextRefused(property)).And.NotContain("Secret");
        }
    }
}

using DataStudio.Wolverine.Services;

namespace DataStudio.Wolverine;

/// <summary>
/// A link to the Dead letter queue with filters set (#320), for a host that shows one failure group or message type on a dashboard or an alert of its own and links it to those dead letters. Set what the link filters by and take its path
/// from <see cref="GetStudioPath" />; a property left <see langword="null" /> filters nothing. A text the page would not keep from its address is refused where it is set. Extend-only (hard rule 7): a sealed, non-positional record with
/// <see langword="init" /> properties and no <see langword="required" /> member.
/// </summary>
public sealed record WolverineDeadLetterLink
{
    /// <summary>
    /// The failure group to show, as the key Wolverine reports for it (what a host that reads the groups through <c>IDeadLetters</c> has), or <see langword="null" /> for any. Only a store that reports failure groups
    /// selects by it, and on any other the page says that the group was not applied.
    /// </summary>
    /// <exception cref="ArgumentException">The value is empty or blank, starts or ends with white space, or is longer than 512 characters.</exception>
    public string? FailureGroup
    {
        get;
        init => field = Kept(value, nameof(FailureGroup));
    }

    /// <summary>
    /// The message type to show, compared exactly, as Wolverine compares it, or <see langword="null" /> for any. Use the full name as Wolverine stored it: a name that finds nothing and is the ending of one longer name opens that one.
    /// </summary>
    /// <exception cref="ArgumentException">The value is empty or blank, starts or ends with white space, or is longer than 512 characters.</exception>
    public string? MessageType
    {
        get;
        init => field = Kept(value, nameof(MessageType));
    }

    /// <summary>The earliest failure time to show, the bound included, or <see langword="null" /> for none. The link carries the whole instant.</summary>
    public DateTimeOffset? From { get; init; }

    /// <summary>The latest failure time to show, the bound included, or <see langword="null" /> for none. The link carries the whole instant.</summary>
    public DateTimeOffset? To { get; init; }

    /// <summary>
    /// The path of the Dead letter queue with these filters, relative to where the host mapped the studio (<see cref="DataStudioOptions.Path" />) and with no leading slash; with no property set, the path
    /// <see cref="WolverinePageExtensions.GetStudioPath" /> gives the page. The query parameters are the studio's own and may change between releases. A link opens the page for whoever follows it, under that visitor's own policies.
    /// </summary>
    /// <param name="store">The message store's address, as Wolverine writes it (<see cref="WolverineStoreResource.Store" />), or <see langword="null" /> for the store the page picks by itself.</param>
    /// <param name="tenantId">The tenant the page is filtered by, or <see langword="null" /> (as Wolverine's default tenant is) for none.</param>
    /// <exception cref="InvalidOperationException"><see cref="From" /> is later than <see cref="To" />: the link could only open an empty list.</exception>
    public string GetStudioPath(string? store = null, string? tenantId = null)
    {
        if (From > To)
        {
            throw new InvalidOperationException(WolverineText.LinkRangeReversed);
        }

        WolverineDeadLetterFilter filter = new() { FailureGroup = FailureGroup, MessageType = MessageType, From = From, To = To };

        return filter.Href(WolverineAddress.DeadLettersRoute, store, WolverineAddress.NormalizeTenant(tenantId));
    }

    private static string? Kept(string? value, string property) =>
        value is null || WolverineDeadLetterFilter.Keeps(value) ? value : throw new ArgumentException(WolverineText.LinkTextRefused(property), property);
}

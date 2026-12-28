using DataStudio.Postgres.Services.Diagnostics;

namespace DataStudio.Postgres;

/// <summary>One database as the studio saw it. Each section is null unless it was asked for and allowed.</summary>
/// <remarks>
/// A result, not a seam: a host may build one in its own tests. Every property has a safe default and none is required, so
/// a property added in a later release breaks nothing.
/// </remarks>
public sealed record PostgresDiagnosticsSnapshot
{
    /// <summary>The JSON shape's version: 1 in this release. Only a removal, a rename or a change of meaning bumps it.</summary>
    public int SchemaVersion { get; init; }

    /// <summary>What produced it, and its version: <c>Data Studio 2.0.0</c>.</summary>
    public string Producer { get; init; } = "";

    /// <summary>When the snapshot was put together. Each part has its own <c>MeasuredAt</c>.</summary>
    public DateTimeOffset GeneratedAt { get; init; }

    /// <summary>
    /// The database, as the studio resolved it: the source's registered name and the database's identity - or, when it
    /// could not be resolved, as it was asked for.
    /// </summary>
    public PostgresDatabaseRef Database { get; init; } = null!;

    /// <summary>
    /// Whether the database was read: <see cref="PostgresReadOutcome.Read" />, <see cref="PostgresReadOutcome.NotFound" />,
    /// <see cref="PostgresReadOutcome.Failed" /> or <see cref="PostgresReadOutcome.TimedOut" />. The last two include a database
    /// that answered no statement while checks that read it could not run: <c>TimedOut</c> when they ran out of time and
    /// none failed, a hanging server say. <c>Read</c> does not say that every check ran: <see cref="ChecksThatCouldNotRun" />
    /// does.
    /// </summary>
    public PostgresReadOutcome Outcome { get; init; }

    /// <summary>Why not, in the studio's own words, when <see cref="Outcome" /> is not <c>Read</c>.</summary>
    public string? Reason { get; init; }

    /// <summary>The server: version, platform, which instance answered.</summary>
    public PostgresServerInfo? Server { get; init; }

    /// <summary>Compute capacity from the host's <see cref="IPostgresCapacitySource" />, when one is registered and answered.</summary>
    public PostgresComputeCapacity? Compute { get; init; }

    /// <summary>The findings, worst first, then by code and key.</summary>
    public IReadOnlyList<PostgresFinding> Findings { get; init; } = [];

    /// <summary>Every check considered, with its outcome, by code.</summary>
    public IReadOnlyList<PostgresCheck> Checks { get; init; } = [];

    /// <summary>When the regular sweep behind the findings read its facts.</summary>
    public DateTimeOffset? FindingsMeasuredAt { get; init; }

    /// <summary>How many findings exist that this request did not include (Activity-grade ones).</summary>
    public int FindingsWithheld { get; init; }

    /// <summary>Database size, growth and the largest tables.</summary>
    public PostgresStorageSection? Storage { get; init; }

    /// <summary>The indexes on the tables the studio judges; <see langword="null" /> unless the request asked for them (<see cref="PostgresDiagnosticsRequest.Indexes" />).</summary>
    public PostgresIndexesSection? Indexes { get; init; }

    /// <summary>The top statements.</summary>
    public PostgresStatementsSection? Statements { get; init; }

    /// <summary>The curated settings and the extensions.</summary>
    public PostgresSettingsSection? Settings { get; init; }

    /// <summary>Connections and headroom.</summary>
    public PostgresConnectionsSection? Connections { get; init; }

    /// <summary>
    /// The connection history of the database's server; <see langword="null" /> unless the request asked for it
    /// (<see cref="PostgresDiagnosticsRequest.ConnectionHistory" />).
    /// </summary>
    public PostgresConnectionHistorySection? ConnectionHistory { get; init; }

    /// <summary>The write-ahead log's counters: records, full-page images and bytes since the statistics last began.</summary>
    public PostgresWalSection? Wal { get; init; }

    /// <summary>
    /// The Connection page's settings (1.1): <b>studio-only</b>. Filled by the studio's own Snapshot download from the visitor's
    /// view of the page and never by <c>IPostgresDiagnostics</c>, so the public read model does not carry it (D31) and the JSON
    /// writes <c>"connection": null</c> for a host's snapshot.
    /// </summary>
    internal ConnectionSnapshotSection? Connection { get; init; }

    /// <summary>
    /// Sections asked for and not included, by section name (<c>statements</c>), with the reason - for the API, the
    /// <see cref="PostgresDiagnosticsRequest.IncludeActivity" /> it would take; in the studio's own download, the gate the
    /// visitor is short of.
    /// </summary>
    public IReadOnlyDictionary<string, string> Withheld { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// The snapshot as the studio's versioned JSON (<c>schemaVersion</c> 1, <c>docs/diagnostics.md</c>): the same shape as the
    /// studio's own download, written with no reflection and no global serializer options, every key always present.
    /// </summary>
    /// <returns>The JSON text, indented.</returns>
    public string ToJson() => DiagnosticsJson.Write(this);

    /// <summary>
    /// The findings as the studio's Health page lists them, a line per check: grouped by <see cref="PostgresFinding.Code" />,
    /// worst severity first and then in the order of <see cref="Checks" /> (a code that is not among them last, by code).
    /// Findings the host accepted (<see cref="PostgresFinding.Accepted" />) are left out, as they are of every count the studio
    /// shows. A snapshot that was not read (<see cref="Outcome" />) or has no findings returns an empty list.
    /// </summary>
    /// <remarks>
    /// A method, not a property, so <see cref="ToJson" /> and the shape of the snapshot stay as they were: the groups are
    /// computed from <see cref="Findings" />, which stay the whole picture.
    /// </remarks>
    /// <returns>The groups, in that order.</returns>
    public IReadOnlyList<PostgresFindingGroup> FindingsByCheck() => FindingGroups.Of(this);

    /// <summary>
    /// The checks that could not run for a reason nobody chose, so that findings may be missing: the entries of
    /// <see cref="Checks" /> that ran out of time (<see cref="PostgresReadOutcome.TimedOut" />) or failed
    /// (<see cref="PostgresReadOutcome.Failed" />, and an outcome this release does not know, which is treated as one), in
    /// their order. A check the server, the platform, the host or the request left out is not one. While this is not empty, no
    /// findings is not an all-clear.
    /// </summary>
    /// <remarks>
    /// A method, not a property, as <see cref="FindingsByCheck" /> is: the snapshot's JSON and shape stay as they were.
    /// An Activity-grade check the request did not include is <see cref="PostgresReadOutcome.Withheld" /> however its run
    /// ended, so it is not listed: ask with <see cref="PostgresDiagnosticsRequest.IncludeActivity" /> to hear of one.
    /// </remarks>
    /// <returns>The checks, in the order of <see cref="Checks" />.</returns>
    public IReadOnlyList<PostgresCheck> ChecksThatCouldNotRun() =>
    [
        .. Checks.Where(static x => x.Outcome is { } outcome
            && outcome is not (PostgresReadOutcome.Read or PostgresReadOutcome.NotApplicable or PostgresReadOutcome.Unavailable
                or PostgresReadOutcome.Withheld or PostgresReadOutcome.NotFound)),
    ];
}

using DataStudio.Marten.Tests.Support;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using DataStudio.Postgres;
using DataStudio.Postgres.Services.Diagnostics;
using DataStudio.Postgres.Services.Health;
using DataStudio.Services.Settings;
using DataStudio.Database.Services;
using DataStudio.Database.Services.Settings;

namespace DataStudio.Marten.Tests.Health;

/// <summary>
/// The diagnostics API through <c>AddMarten()</c> (API design §1.9, §5.3), over the health harness's real container: an
/// unknown source or database is a value, never an exception; Activity-grade findings, evidence and findings about one tenant
/// need <c>IncludeActivity</c>; a hidden document type's finding never leaves the sweeper; the catalogue holds Marten's codes;
/// and a call logs at Debug and nowhere higher. The store never connects, so the sections a test asks for fail as values.
/// </summary>
public class DiagnosticsServiceTests
{
    private const string ActivitySentinel = "SENTINEL-ACTIVITY-FINDING";
    private const string EvidenceSentinel = "SENTINEL-EVIDENCE-pid-4242";
    private const string TenantSentinel = "SENTINEL-TENANT-acme";
    private const string HiddenSentinel = "SENTINEL-HIDDEN-TYPE";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static IPostgresDiagnostics Diagnostics(HealthHarness harness) => harness.Services.GetRequiredService<IPostgresDiagnostics>();

    private static PostgresDatabaseRef Database(HealthHarness harness) => new("default", harness.Scope.DatabaseId);

    private static PostgresDiagnosticsRequest Including(bool activity) => PostgresDiagnosticsRequest.FindingsOnly with { IncludeActivity = activity };

    [Fact]
    public async Task The_connection_page_has_a_path_under_Marten_Studio_too_and_it_is_the_route_its_navigation_names()
    {
        await using HealthHarness harness = HealthHarness.Create();

        string path = Diagnostics(harness).GetStudioPath(Database(harness), PostgresPage.Connection);

        // Issue #55: the same page, the same route and the store's scope, in both studios; Data Studio re-roots it under /marten.
        path.Should().StartWith("postgres/database/connection?store=default&db=");
        DataStudio.Marten.Services.MartenDescriptor.Instance.Navigation(DataStudio.Marten.Tests.Support.MartenSpine.Settings()).SelectMany(static x => x.Items)
            .Should().Contain(x => x.Route == "postgres/database/connection");
    }

    /// <summary>
    /// Issue #84: in a Marten host the Overview's path is the Marten module's home, the page itself - not the Postgres module's
    /// address, which the studio answers with a redirect - and the composed route table says it is a page of the module that
    /// draws something.
    /// </summary>
    [Fact]
    public async Task The_overview_path_is_the_Marten_modules_home_and_a_page_of_the_composed_route_table_not_the_redirecting_one()
    {
        await using HealthHarness harness = HealthHarness.Create();

        string path = Diagnostics(harness).GetStudioPath(Database(harness), PostgresPage.Overview);

        path.Should().StartWith("marten?store=default&db=").And.NotStartWith("postgres");

        DatabaseStudioModule module = new(
            DataStudio.Marten.Services.MartenDescriptor.Instance,
            DataStudio.Marten.Tests.Support.MartenSpine.Settings(),
            new StudioCapabilityGuard(DataStudio.Marten.Tests.Support.MartenSpine.Settings()));
        StudioShellDescriptor shell = StudioModuleComposition.Compose([module]);

        string address = path[..path.IndexOf('?', StringComparison.Ordinal)];
        address.Should().Be(shell.Modules.Single().HomeRoute, "the studio's own home for the module that owns the database");

        Microsoft.AspNetCore.Components.RouteData? matched = shell.Routes.Match(address);
        matched.Should().NotBeNull();
        matched!.PageType.Name.Should().Be("Overview");
        matched.PageType.Assembly.Should().BeSameAs(typeof(DataStudio.StoreKit.StoreKitAssembly).Assembly, "the store kit's page, served at the Marten module's segment, not the Postgres module's StudioHome");
        shell.ModuleOf(matched.PageType)!.HomeRoute.Should().Be(address);

        shell.Routes.Match("postgres")!.PageType.Name.Should().Be("StudioHome", "the address the old path named is the one that redirects");
    }

    [Fact]
    public async Task An_unknown_source_or_database_is_NotFound_and_never_throws()
    {
        await using HealthHarness harness = HealthHarness.Create();

        PostgresDiagnosticsSnapshot source = await Diagnostics(harness).GetSnapshotAsync(new PostgresDatabaseRef("no-such-store", ""), PostgresDiagnosticsRequest.AllSections, Token);
        PostgresDiagnosticsSnapshot database = await Diagnostics(harness).GetSnapshotAsync(new PostgresDatabaseRef("default", "no-such-database"), PostgresDiagnosticsRequest.AllSections, Token);

        source.Outcome.Should().Be(PostgresReadOutcome.NotFound);
        source.Reason.Should().NotBeNullOrWhiteSpace();
        source.Findings.Should().BeEmpty();
        source.Storage.Should().BeNull("nothing is read for a database that is not there");

        database.Outcome.Should().Be(PostgresReadOutcome.NotFound);
        harness.Script.Runs.Should().BeEmpty("no sweep runs for a database nobody has");
    }

    [Fact]
    public async Task Listing_yields_the_stores_database_and_a_snapshot_names_it_by_the_stores_key()
    {
        await using HealthHarness harness = HealthHarness.Create();

        List<PostgresDatabaseRef> listed = [];
        await foreach (PostgresDatabaseRef database in Diagnostics(harness).ListDatabasesAsync(Token))
        {
            listed.Add(database);
        }

        listed.Should().ContainSingle().Which.Should().Be(Database(harness));

        PostgresDiagnosticsSnapshot snapshot = await Diagnostics(harness).GetSnapshotAsync(new PostgresDatabaseRef("DEFAULT", ""), Including(false), Token);

        snapshot.Outcome.Should().Be(PostgresReadOutcome.Read);
        snapshot.Database.Should().Be(Database(harness), "the source's own key and the database's identity, whatever the caller spelt");
        snapshot.Producer.Should().StartWith("Data Studio ");
    }

    [Fact]
    public async Task Activity_grade_findings_and_evidence_need_IncludeActivity()
    {
        await using HealthHarness harness = HealthHarness.Create();
        harness.Script
            .Finds("C90", HealthSeverity.Warning, ActivitySentinel)
            .Finds("T90", HealthSeverity.Warning, "A table is read whole", static x =>
            {
                x.Subject = "public.orders";
                x.Evidence.Add(new HealthEvidence("Rows", "300 million"));
                x.Evidence.Add(new HealthEvidence("Session 1", EvidenceSentinel, HealthGate.Activity));
            });

        PostgresDiagnosticsSnapshot without = await Diagnostics(harness).GetSnapshotAsync(Database(harness), Including(false), Token);
        PostgresDiagnosticsSnapshot with = await Diagnostics(harness).GetSnapshotAsync(Database(harness), Including(true), Token);

        string hidden = without.ToJson();
        hidden.Should().NotContain(ActivitySentinel).And.NotContain(EvidenceSentinel);
        without.FindingsWithheld.Should().Be(1);
        without.Checks.Single(static x => x.Code == "C90").Outcome.Should().Be(PostgresReadOutcome.Withheld);
        without.Findings.Single(static x => x.Code == "T90").Evidence.Should().Contain(new KeyValuePair<string, string>("Session 1", HostGate.WithheldValue))
            .And.Contain(new KeyValuePair<string, string>("Rows", "300 million"));

        with.ToJson().Should().Contain(ActivitySentinel).And.Contain(EvidenceSentinel);
        with.FindingsWithheld.Should().Be(0);
        with.Checks.Single(static x => x.Code == "C90").Outcome.Should().Be(PostgresReadOutcome.Read);
        harness.Script.Runs["C90"].Should().Be(1, "both calls share the one regular sweep");
    }

    [Fact]
    public async Task A_finding_about_one_tenant_needs_IncludeActivity()
    {
        await using HealthHarness harness = HealthHarness.Create();
        harness.Script.Finds("T90", HealthSeverity.Warning, "One tenant's table", static x => x.TenantId = TenantSentinel);

        PostgresDiagnosticsSnapshot without = await Diagnostics(harness).GetSnapshotAsync(Database(harness), Including(false), Token);
        PostgresDiagnosticsSnapshot with = await Diagnostics(harness).GetSnapshotAsync(Database(harness), Including(true), Token);

        without.ToJson().Should().NotContain(TenantSentinel);
        without.Findings.Should().BeEmpty();
        without.FindingsWithheld.Should().Be(1);

        with.Findings.Should().ContainSingle().Which.TenantId.Should().Be(TenantSentinel);
        with.Findings[0].Key.Should().Be("T90", "the key is the finding's, and the tenant is its own property");
    }

    [Fact]
    public async Task A_hidden_document_types_finding_is_never_returned_or_counted()
    {
        await using HealthHarness harness = HealthHarness.Create(studio: static x => x.IsDocumentTypeVisible = static type => type != typeof(HiddenHealthThing));
        harness.Script.Finds("T90", HealthSeverity.Critical, HiddenSentinel, static x => x.DocumentTypes.Add(typeof(HiddenHealthThing)));

        PostgresDiagnosticsSnapshot snapshot = await Diagnostics(harness).GetSnapshotAsync(Database(harness), Including(true), Token);

        snapshot.ToJson().Should().NotContain(HiddenSentinel);
        snapshot.Findings.Should().BeEmpty();
        snapshot.FindingsWithheld.Should().Be(0, "the sweeper drops it before anything counts it");
    }

    [Fact]
    public async Task The_catalogue_holds_Martens_codes_with_their_variants()
    {
        Type[] every =
        [
            .. DataStudio.Marten.Services.MartenDescriptor.Instance.HealthCheckAssemblies
                .Select(static x => x.Assembly).Distinct().SelectMany(HealthCheckRegistry.Discover),
        ];

        await using HealthHarness harness = HealthHarness.Create(checks: every);
        IReadOnlyList<PostgresCheck> checks = Diagnostics(harness).Checks;

        checks.Select(static x => x.Code).Should().Contain(["D01", "E02", "K01", "T09", "C08", "T03"]).And.BeInAscendingOrder(StringComparer.Ordinal);
        checks.Single(static x => x.Code == "T03").Variants.Should().Equal("index", "partitions");
        checks.Single(static x => x.Code == "T02").RequiresActivity.Should().BeTrue();
        checks.Should().OnlyContain(static x => x.Outcome == null, "the catalogue is what the studio runs, with no outcome");
        harness.Script.Runs.Should().BeEmpty("reading the catalogue reads nothing");
    }

    [Fact]
    public async Task Sections_past_the_activity_gate_are_named_as_withheld_and_a_failing_read_is_a_value()
    {
        await using HealthHarness harness = HealthHarness.Create();

        PostgresDiagnosticsSnapshot snapshot = await Diagnostics(harness).GetSnapshotAsync(Database(harness), PostgresDiagnosticsRequest.AllSections, Token);

        snapshot.Statements.Should().BeNull();
        snapshot.Withheld.Should().ContainKey("statements").And.ContainKey("connections.byApplication");
        snapshot.Storage.Should().NotBeNull();
        snapshot.Storage!.Outcome.Should().NotBe(PostgresReadOutcome.Read, "the harness's store refuses every connection");
        snapshot.Storage.Reason.Should().NotBeNullOrWhiteSpace();
        snapshot.Settings!.Outcome.Should().NotBe(PostgresReadOutcome.Read);
        snapshot.Connections!.Outcome.Should().NotBe(PostgresReadOutcome.Read);
        snapshot.Wal.Should().NotBeNull("AllSections asks for the write-ahead log too (issue #31)");
        snapshot.Wal!.Outcome.Should().NotBe(PostgresReadOutcome.Read, "the same store refuses the Replication page's read");
        snapshot.Withheld.Should().NotContainKey("wal", "nothing in it is Activity-grade");
    }

    /// <summary>
    /// Packet 760-IX: the indexes are the regular sweep's own read, so a request that leaves them out has none, <c>AllSections</c>
    /// has them, a sweep that kept no index read says so in the studio's words, and asking starts no sweep and no read of its own.
    /// </summary>
    [Fact]
    public async Task The_indexes_section_is_null_unless_asked_and_a_sweep_that_kept_no_index_read_says_so()
    {
        await using HealthHarness harness = HealthHarness.Create();
        harness.Script.Finds("T90", HealthSeverity.Warning, "A table is read whole", static x => x.Subject = "public.orders");

        PostgresDiagnosticsSnapshot without = await Diagnostics(harness).GetSnapshotAsync(Database(harness), PostgresDiagnosticsRequest.FindingsOnly, Token);
        without.Indexes.Should().BeNull();
        without.ToJson().Should().Contain("\"indexes\": null", "the key is always written");
        int runs = harness.Script.Runs["T90"];

        PostgresDiagnosticsSnapshot all = await Diagnostics(harness).GetSnapshotAsync(Database(harness), PostgresDiagnosticsRequest.AllSections, Token);
        PostgresDiagnosticsRequest.AllSections.Indexes.Should().BeTrue();

        all.Indexes.Should().NotBeNull();
        all.Indexes!.Outcome.Should().Be(PostgresReadOutcome.Unavailable, "the harness's sweep kept no index read");
        all.Indexes.Reason.Should().Be(IndexInventory.NotReadNote);
        all.Indexes.Indexes.Should().BeEmpty();
        all.Withheld.Should().NotContainKey("indexes", "nothing in it is Activity-grade");
        harness.Script.Runs["T90"].Should().Be(runs, "the section is built from the sweep the snapshot already holds: no second sweep, no statement of its own");

        PostgresDiagnosticsSnapshot only = await Diagnostics(harness).GetSnapshotAsync(
            Database(harness),
            PostgresDiagnosticsRequest.FindingsOnly with { Indexes = true },
            Token);
        only.Indexes.Should().NotBeNull();
        only.Storage.Should().BeNull();
    }

    /// <summary>
    /// W5-API-fix F6: when every check that reads the catalog failed to reach the database, the sections asked for are not read
    /// - each says so - so a dead database costs no further failed connection and no 9251 Warning per section.
    /// </summary>
    [Fact]
    public async Task A_database_the_sweep_could_not_reach_is_asked_nothing_more()
    {
        await using HealthHarness harness = HealthHarness.Create(checks: [typeof(ScriptedConfigurationCheck), typeof(ScriptedCatalogCheck), typeof(ScriptedDeeperCheck)]);
        harness.Script.Throws("T90", new Npgsql.NpgsqlException("SENTINEL-CONNECTION-WORDS", new System.Net.Sockets.SocketException(10061)));

        PostgresDiagnosticsSnapshot snapshot = await Diagnostics(harness).GetSnapshotAsync(
            Database(harness),
            PostgresDiagnosticsRequest.AllSections with { IncludeActivity = true, RunDeeperChecks = true },
            Token);

        snapshot.Outcome.Should().Be(PostgresReadOutcome.Failed, snapshot.Reason);
        snapshot.Checks.Single(static x => x.Code == "T90").Outcome.Should().Be(PostgresReadOutcome.Failed);

        foreach ((string Name, PostgresReadOutcome? Outcome, string? Reason) section in new (string, PostgresReadOutcome?, string?)[]
        {
            ("storage", snapshot.Storage?.Outcome, snapshot.Storage?.Reason),
            ("indexes", snapshot.Indexes?.Outcome, snapshot.Indexes?.Reason),
            ("statements", snapshot.Statements?.Outcome, snapshot.Statements?.Reason),
            ("settings", snapshot.Settings?.Outcome, snapshot.Settings?.Reason),
            ("connections", snapshot.Connections?.Outcome, snapshot.Connections?.Reason),
            ("wal", snapshot.Wal?.Outcome, snapshot.Wal?.Reason),
        })
        {
            section.Outcome.Should().Be(PostgresReadOutcome.Failed, section.Name + " is there, and says it was not read");
            section.Reason.Should().Be(PostgresDiagnosticsService.NotReachedSection, section.Name);
        }

        snapshot.ToJson().Should().NotContain("SENTINEL-CONNECTION-WORDS");
        harness.Logs.Entries.Should().NotContain(static x => x.EventId.Id == 9251, "no section was read, so none failed");
        harness.Script.Runs.Should().NotContainKey("E90", "no costlier sweep is started for a database that cannot be reached");
    }

    /// <summary>
    /// #345: a database no check that reads it got an answer from was not read - <c>TimedOut</c> when they only ran out of time, as
    /// for a hanging server, and <c>Failed</c> when one failed - and is asked nothing more. The in-process checks (K90 and K91
    /// here, C01 in a real host) run whatever the server does, and do not make it <c>Read</c>.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_database_that_does_not_answer_in_time_is_not_Read_and_is_asked_nothing_more(bool oneFailed)
    {
        await using HealthHarness harness = HealthHarness.Create();
        harness.Script.Throws("T90", new TimeoutException("SENTINEL-TIMEOUT"));
        harness.Script.Throws("C90", oneFailed ? new InvalidOperationException("scripted") : new TimeoutException("SENTINEL-TIMEOUT"));

        PostgresDiagnosticsSnapshot snapshot = await Diagnostics(harness).GetSnapshotAsync(
            Database(harness),
            PostgresDiagnosticsRequest.AllSections with { IncludeActivity = true, RunDeeperChecks = true },
            Token);

        PostgresReadOutcome expected = oneFailed ? PostgresReadOutcome.Failed : PostgresReadOutcome.TimedOut;

        snapshot.Outcome.Should().Be(expected, snapshot.Reason);
        snapshot.Reason.Should().Be("No check that reads the database could: " + (oneFailed
            ? "The check failed: InvalidOperationException. " + HealthSweeper.MessageIsLogged
            : "The check's statement timed out; it is tried again at the next interval."));

        snapshot.Checks.Single(static x => x.Code == "K90").Outcome.Should().Be(PostgresReadOutcome.Read);
        snapshot.ChecksThatCouldNotRun().Select(static x => x.Code).Should().BeEquivalentTo(["T90", "C90"]);

        foreach ((string Name, PostgresReadOutcome? Outcome, string? Reason) section in new (string, PostgresReadOutcome?, string?)[]
        {
            ("storage", snapshot.Storage?.Outcome, snapshot.Storage?.Reason),
            ("indexes", snapshot.Indexes?.Outcome, snapshot.Indexes?.Reason),
            ("statements", snapshot.Statements?.Outcome, snapshot.Statements?.Reason),
            ("settings", snapshot.Settings?.Outcome, snapshot.Settings?.Reason),
            ("connections", snapshot.Connections?.Outcome, snapshot.Connections?.Reason),
            ("wal", snapshot.Wal?.Outcome, snapshot.Wal?.Reason),
        })
        {
            section.Outcome.Should().Be(expected, section.Name + " carries the snapshot's own outcome");
            section.Reason.Should().Be(PostgresDiagnosticsService.NotReachedSection, section.Name);
        }

        harness.Script.Runs.Should().NotContainKey("E90", "no costlier sweep is started for a database that was not read");
    }

    /// <summary>
    /// The real checks, over a store that refuses every connection. Several of them end checked without asking the database
    /// anything (E08 among them: the store registers no DCB tag types), which is no answer from it.
    /// </summary>
    [Fact]
    public async Task A_Marten_host_whose_database_refuses_connections_is_Failed_although_some_checks_asked_it_nothing()
    {
        Type[] every =
        [
            .. DataStudio.Marten.Services.MartenDescriptor.Instance.HealthCheckAssemblies
                .Select(static x => x.Assembly).Distinct().SelectMany(HealthCheckRegistry.Discover),
        ];
        await using HealthHarness harness = HealthHarness.Create(checks: every);

        PostgresDiagnosticsSnapshot snapshot = await Diagnostics(harness).GetSnapshotAsync(
            Database(harness), PostgresDiagnosticsRequest.AllSections with { IncludeActivity = true }, Token);

        snapshot.Checks.Single(static x => x.Code == "E08").Outcome.Should().Be(PostgresReadOutcome.Read, "the case this is about: it reads the catalog and asked nothing");
        snapshot.Outcome.Should().Be(PostgresReadOutcome.Failed, snapshot.Reason);
        snapshot.Reason.Should().StartWith("No check that reads the database could: ");
        snapshot.ChecksThatCouldNotRun().Should().NotBeEmpty();
        snapshot.Storage!.Reason.Should().Be(PostgresDiagnosticsService.NotReachedSection);
    }

    /// <summary>#345: one check that read the database says it was read, however many others ran out of time.</summary>
    [Fact]
    public async Task A_database_one_catalog_check_read_is_Read_although_another_ran_out_of_time()
    {
        await using HealthHarness harness = HealthHarness.Create();
        harness.Script.Throws("C90", new TimeoutException("scripted"));

        PostgresDiagnosticsSnapshot snapshot = await Diagnostics(harness).GetSnapshotAsync(
            Database(harness), PostgresDiagnosticsRequest.FindingsOnly with { IncludeActivity = true }, Token);

        snapshot.Outcome.Should().Be(PostgresReadOutcome.Read, snapshot.Reason);
        snapshot.ChecksThatCouldNotRun().Select(static x => x.Code).Should().Equal("C90");
    }

    /// <summary>
    /// #345: what says the database was read is a statement that came back, not a check that ended checked. A scripted catalog
    /// check that ends checked stands for one whose statement did, so this sweep is made by hand.
    /// </summary>
    [Fact]
    public void A_check_that_ended_checked_without_a_statement_is_no_answer_from_the_database()
    {
        HealthSweep sweep = SweepOf(Result(HealthCheckOutcome.Checked), Missed("It timed out.", HealthUnavailableReason.TimedOut));

        PostgresDiagnosticsService.Reached(sweep, out PostgresReadOutcome outcome, out string? reason).Should().BeFalse();
        outcome.Should().Be(PostgresReadOutcome.TimedOut);
        reason.Should().Be("No check that reads the database could: It timed out.");
    }

    [Fact]
    public async Task A_sweep_that_missed_nothing_is_Read_although_it_asked_the_database_nothing()
    {
        await using HealthHarness harness = HealthHarness.Create(checks: [typeof(ScriptedConfigurationCheck)]);

        PostgresDiagnosticsSnapshot snapshot = await Diagnostics(harness).GetSnapshotAsync(
            Database(harness), PostgresDiagnosticsRequest.FindingsOnly, Token);

        snapshot.Outcome.Should().Be(PostgresReadOutcome.Read, snapshot.Reason);
    }

    [Fact]
    public async Task A_check_that_ran_out_of_time_is_listed_only_for_a_request_that_includes_it()
    {
        await using HealthHarness harness = HealthHarness.Create();
        harness.Script.Throws("C90", new TimeoutException("scripted"));

        PostgresDiagnosticsSnapshot snapshot = await Diagnostics(harness).GetSnapshotAsync(
            Database(harness), PostgresDiagnosticsRequest.FindingsOnly with { IncludeActivity = true }, Token);

        snapshot.ChecksThatCouldNotRun().Select(static x => x.Code).Should().Equal("C90");

        // C90 is Activity-grade: a request that does not include it is told it is withheld, not how its run ended.
        PostgresDiagnosticsSnapshot without = await Diagnostics(harness).GetSnapshotAsync(Database(harness), PostgresDiagnosticsRequest.FindingsOnly, Token);

        without.Checks.Single(static x => x.Code == "C90").Outcome.Should().Be(PostgresReadOutcome.Withheld);
        without.ChecksThatCouldNotRun().Should().BeEmpty();
    }

    [Fact]
    public async Task A_database_that_refused_every_check_a_privilege_answered_and_is_Read()
    {
        await using HealthHarness harness = HealthHarness.Create();
        Npgsql.PostgresException refused = new("permission denied", "ERROR", "ERROR", "42501");
        harness.Script.Throws("T90", refused).Throws("C90", refused);

        PostgresDiagnosticsSnapshot snapshot = await Diagnostics(harness).GetSnapshotAsync(
            Database(harness), PostgresDiagnosticsRequest.FindingsOnly with { IncludeActivity = true }, Token);

        snapshot.Outcome.Should().Be(PostgresReadOutcome.Read, snapshot.Reason);
        snapshot.ChecksThatCouldNotRun().Should().BeEmpty("a refused privilege is the host's choice");
    }

    /// <summary>
    /// The reason is that of a check that tried the database, not of the ones the sweep's budget cut off for it; and a check the host
    /// left out with no answer from the server (no SQLSTATE) is no answer.
    /// </summary>
    [Fact]
    public void The_reason_of_a_database_that_timed_out_is_that_of_a_check_that_tried_it()
    {
        HealthSweep sweep = SweepOf(
            Missed("No extension.", HealthUnavailableReason.HostChoice),
            Missed("Never started.", HealthUnavailableReason.SweepBudget),
            Missed("Never started.", HealthUnavailableReason.SweepBudget),
            Missed("It timed out.", HealthUnavailableReason.TimedOut));

        PostgresDiagnosticsService.Reached(sweep, out PostgresReadOutcome outcome, out string? reason).Should().BeFalse();
        outcome.Should().Be(PostgresReadOutcome.TimedOut);
        reason.Should().Be("No check that reads the database could: It timed out.");
    }

    [Fact]
    public void The_reason_of_a_failed_database_is_a_failed_checks_however_many_ran_out_of_time()
    {
        HealthSweep sweep = SweepOf(
            Missed("It timed out.", HealthUnavailableReason.TimedOut),
            Missed("It timed out.", HealthUnavailableReason.TimedOut),
            Result(HealthCheckOutcome.Failed, new HealthCheckProblem("It failed.", null, null)));

        PostgresDiagnosticsService.Reached(sweep, out PostgresReadOutcome outcome, out string? reason).Should().BeFalse();
        outcome.Should().Be(PostgresReadOutcome.Failed);
        reason.Should().Be("No check that reads the database could: It failed.");
    }

    private static HealthCheckResult Result(HealthCheckOutcome outcome, HealthCheckProblem? problem = null) =>
        new(HealthCheckRegistry.Describe(typeof(ScriptedCatalogCheck)), outcome, [], null, problem, [], TimeSpan.Zero);

    private static HealthCheckResult Missed(string reason, HealthUnavailableReason kind) =>
        Result(HealthCheckOutcome.Unavailable, new HealthCheckProblem(reason, null, null, UnavailableReason: kind));

    private static HealthSweep SweepOf(params HealthCheckResult[] results) =>
        new("default", "db", HealthSweepKind.Regular, DateTimeOffset.UnixEpoch, TimeSpan.Zero, results);

    [Fact]
    public async Task A_call_is_logged_at_Debug_with_codes_and_counts_and_never_higher()
    {
        await using HealthHarness harness = HealthHarness.Create();
        harness.Script.Finds("T90", HealthSeverity.Warning, "A table is read whole", static x => x.Subject = "public.orders");

        await Diagnostics(harness).GetSnapshotAsync(Database(harness), Including(false), Token);

        CapturedLogEntry read = harness.Logs.Entries.Should().ContainSingle(static x => x.EventId.Id == 9250).Subject;
        read.Level.Should().Be(LogLevel.Debug);
        read.Message.Should().Contain("1 findings").And.NotContain("public.orders", "a log line carries counts, never a finding's subject");
        harness.Logs.Entries.Where(static x => x.EventId.Id is >= 9250 and <= 9254).Should().OnlyContain(static x => x.Level == LogLevel.Debug);
    }
}

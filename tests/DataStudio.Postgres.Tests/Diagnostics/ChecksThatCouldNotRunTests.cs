namespace DataStudio.Postgres.Tests.Diagnostics;

/// <summary>The public list of the checks that could not run (#345): what keeps a summary with no findings from reading as an all-clear.</summary>
public class ChecksThatCouldNotRunTests
{
    [Theory]
    [InlineData(PostgresReadOutcome.Read)]
    [InlineData(PostgresReadOutcome.Failed)]
    [InlineData(PostgresReadOutcome.TimedOut)]
    public void It_lists_the_timed_out_the_failed_and_the_unknown_in_the_order_of_Checks_whatever_the_snapshots_outcome(PostgresReadOutcome snapshotOutcome)
    {
        PostgresDiagnosticsSnapshot snapshot = new()
        {
            Outcome = snapshotOutcome,
            Checks =
            [
                Check("T01", PostgresReadOutcome.Read),
                Check("T02", PostgresReadOutcome.TimedOut),
                Check("T03", PostgresReadOutcome.NotApplicable),
                Check("T04", PostgresReadOutcome.Unavailable),
                Check("T05", PostgresReadOutcome.Failed),
                Check("T06", PostgresReadOutcome.Withheld),
                Check("T07", PostgresReadOutcome.NotFound),
                Check("T08", (PostgresReadOutcome) 99),
                Check("T09", null),
            ],
        };

        snapshot.ChecksThatCouldNotRun().Select(static x => x.Code).Should().Equal("T02", "T05", "T08");
    }

    [Fact]
    public void A_snapshot_with_no_check_has_none() =>
        new PostgresDiagnosticsSnapshot().ChecksThatCouldNotRun().Should().BeEmpty();

    private static PostgresCheck Check(string code, PostgresReadOutcome? outcome) => new() { Code = code, Outcome = outcome };
}

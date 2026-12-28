namespace DataStudio.Database.Services.Health;

/// <summary>
/// The one rule of "this check could not run for a reason nobody chose", which every surface that could give an all-clear asks: the Health page, the
/// Overviews, the Stores chip and the diagnostics engine.
/// </summary>
internal static class HealthRunRule
{
    /// <summary>
    /// Whether a run that ended this way leaves findings possibly short: it failed, or it ran out of time (a statement timeout, a lock wait, its own
    /// budget) or of the sweep's. What the host chose (no extension, a missing privilege) and the studio's own pool share are not this: they are
    /// stable states the status table lists.
    /// </summary>
    /// <param name="outcome">How the run ended.</param>
    /// <param name="reason">Which kind of expected state kept it from checking, or <see langword="null" />.</param>
    public static bool CouldNotRun(HealthCheckOutcome outcome, HealthUnavailableReason? reason) =>
        outcome == HealthCheckOutcome.Failed
        || (outcome == HealthCheckOutcome.Unavailable && reason is HealthUnavailableReason.TimedOut or HealthUnavailableReason.SweepBudget);
}

using JasperFx.Events;

using DataStudio.Services.Json;

namespace DataStudio.StoreKit.Services.Events;

/// <summary>A stream's events for a walk, in version order, read a row at a time by the module's own statement.</summary>
/// <param name="after">The version the first event comes after.</param>
/// <param name="through">The last version to read, or <see langword="null" /> for the stream's end.</param>
/// <param name="limit">How many events to read at most, or <see langword="null" /> for all of them.</param>
/// <param name="cancellationToken">Cancels the read.</param>
internal delegate IAsyncEnumerable<IEvent> StepReader(long after, long? through, int? limit, CancellationToken cancellationToken);

/// <summary>The stepper's two walks over a stream: to the window around a version, and on to the next change of a value. The module opens the stream, binds the fold and reads the events.</summary>
internal static class StepWalks
{
    /// <summary>How many events one window holds.</summary>
    public const int WindowSize = 20;

    /// <summary>One walk over the stream to the window around <paramref name="target" />, and the window's steps.</summary>
    public static async Task<StepRun> RunAsync(AggregateWalk walk, StepReader read, Func<object, string> toJson, long target, CancellationToken cancellationToken)
    {
        long from = ((target - 1) / WindowSize * WindowSize) + 1;
        StepRun run = new() { Mode = walk.Mode, ModeReason = walk.ModeReason };

        // The events before the window, streamed past the fold and never held.
        if (from > 1)
        {
            await foreach (IEvent before in read(0, from - 1, null, cancellationToken).ConfigureAwait(false))
            {
                WalkOutcome outcome = await walk.FeedAsync(before, cancellationToken).ConfigureAwait(false);
                run.LastBefore = before.Version;

                if (outcome.Kind == WalkOutcomeKind.Failed)
                {
                    run.PrefixFailure = before.Version;
                    return run;
                }

                if (outcome.Kind == WalkOutcomeKind.Refused)
                {
                    return run.Refused(walk, outcome.Refusal!, before.Version);
                }
            }
        }

        run.StateBefore = walk.StateJson();

        // The window: at most one more than it shows, so whether there is another is answered without a count.
        List<IEvent> window = [];
        await foreach (IEvent next in read(from - 1, null, WindowSize + 1, cancellationToken).ConfigureAwait(false))
        {
            window.Add(next);
        }

        string? previous = run.StateBefore;

        for (int index = 0; index < Math.Min(WindowSize, window.Count); index++)
        {
            IEvent next = window[index];
            WalkOutcome outcome = await walk.FeedAsync(next, cancellationToken).ConfigureAwait(false);

            if (outcome.Kind == WalkOutcomeKind.Refused)
            {
                return run.Refused(walk, outcome.Refusal!, next.Version);
            }

            AggregateStep step = Step(toJson, next);

            if (outcome.Kind == WalkOutcomeKind.Failed)
            {
                run.Steps.Add(step with { Failure = outcome.Failure });
                run.StoppedAt = next.Version;
                run.Mode = walk.Mode;
                run.ModeReason = walk.ModeReason;
                return run;
            }

            string? after = walk.StateJson();
            run.Steps.Add(step with { StateJson = after, Changes = Changes(previous, after) });
            previous = after;
        }

        run.HasMore = window.Count > WindowSize;
        run.Mode = walk.Mode;
        run.ModeReason = walk.ModeReason;
        return run;
    }

    /// <summary>The walk for the search: to the version, then on until the value at the path differs or a fold throws.</summary>
    public static async Task<StepSearch> SearchAsync(
        AggregateWalk walk,
        StepReader read,
        long after,
        IReadOnlyList<JsonPathSegment> segments,
        string display,
        CancellationToken cancellationToken)
    {
        StepSearch found = new() { Path = display, AfterVersion = after };

        if (after > 0)
        {
            await foreach (IEvent before in read(0, after, null, cancellationToken).ConfigureAwait(false))
            {
                WalkOutcome outcome = await walk.FeedAsync(before, cancellationToken).ConfigureAwait(false);

                if (outcome.Kind == WalkOutcomeKind.Failed)
                {
                    // The stepper stops there, so nothing after it changes anything it can show.
                    return found with { FoundVersion = before.Version, FoundFailure = true };
                }

                if (outcome.Kind == WalkOutcomeKind.Refused)
                {
                    return found with { Refusal = outcome.Refusal };
                }
            }
        }

        string value = StepPaths.ValueAt(walk.StateJson(), segments);
        long? scanned = null;
        int count = 0;

        await foreach (IEvent next in read(after, null, AggregateStepLimits.SearchLimit, cancellationToken).ConfigureAwait(false))
        {
            count++;
            WalkOutcome outcome = await walk.FeedAsync(next, cancellationToken).ConfigureAwait(false);

            if (outcome.Kind == WalkOutcomeKind.Failed)
            {
                return found with { FoundVersion = next.Version, FoundFailure = true };
            }

            if (outcome.Kind == WalkOutcomeKind.Refused)
            {
                return found with { Refusal = outcome.Refusal, ScannedThrough = scanned };
            }

            string now = StepPaths.ValueAt(walk.StateJson(), segments);

            if (!string.Equals(now, value, StringComparison.Ordinal))
            {
                return found with { FoundVersion = next.Version };
            }

            scanned = next.Version;
        }

        return found with { ScannedThrough = scanned, ReachedLimit = count >= AggregateStepLimits.SearchLimit };
    }

    /// <summary>One event as a step, before it is folded: what it is, and its body as the aggregate is handed it.</summary>
    private static AggregateStep Step(Func<object, string> toJson, IEvent next) =>
        new(
            next.Sequence,
            next.Version,
            next.EventTypeName,
            next.DotNetTypeName,
            next.Timestamp,
            next.TenantId,
            next.Data is null ? null : toJson(next.Data));

    /// <summary>How many values differ, by the JSON toolkit's own differ; null when there is no aggregate on one side.</summary>
    private static int? Changes(string? before, string? after)
    {
        if (before is null || after is null)
        {
            return null;
        }

        JsonDiffResult diff = RoundTripDiffer.Diff(before, after);
        return diff.IsFaulted ? null : diff.Count;
    }
}

/// <summary>One walk's result: the window's steps, the aggregate before them, and where the walk stopped.</summary>
internal sealed class StepRun
{
    public List<AggregateStep> Steps { get; } = [];

    public string? StateBefore { get; set; }

    public bool HasMore { get; set; }

    public AggregateStepMode Mode { get; set; }

    public string? ModeReason { get; set; }

    /// <summary>The version of the last event before the window, when there was one.</summary>
    public long? LastBefore { get; set; }

    /// <summary>The version of an event before the window whose fold threw.</summary>
    public long? PrefixFailure { get; set; }

    public long? StoppedAt { get; set; }

    public string? Refusal { get; set; }

    public long? RefusedAt { get; set; }

    /// <summary>This walk, ended by an event it will not fold.</summary>
    public StepRun Refused(AggregateWalk walk, string reason, long version)
    {
        Refusal = reason;
        RefusedAt = version;
        Mode = walk.Mode;
        ModeReason = walk.ModeReason;
        return this;
    }
}

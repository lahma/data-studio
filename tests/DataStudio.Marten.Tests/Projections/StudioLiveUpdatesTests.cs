using DataStudio.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using DataStudio.Database.Services.Live;

namespace DataStudio.Marten.Tests.Projections;

/// <summary>
/// The per-page polling loop: it pauses while nobody is looking, it never lets a tick escape as an
/// unobserved exception, and it gives the browser's .NET reference back.
/// </summary>
public class StudioLiveUpdatesTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(25);

    /// <summary>How long a test waits for something that should happen.</summary>
    private static readonly TimeSpan Generous = TimeSpan.FromSeconds(10);

    /// <summary>How long a test watches for something that should <em>not</em> happen.</summary>
    private static readonly TimeSpan Window = TimeSpan.FromMilliseconds(400);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Starting_watches_the_tab_and_ticks_on_the_interval()
    {
        var js = new FakeJsRuntime();
        await using var updates = new StudioLiveUpdates(js, NullLogger<StudioLiveUpdates>.Instance, DatabaseLiveLogs.For());

        var ticked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await updates.StartAsync(Interval, _ =>
        {
            ticked.TrySetResult();
            return Task.CompletedTask;
        }, Token);

        await ticked.Task.WaitAsync(Generous, Token);

        js.Calls.Should().Contain("martenStudio.visibility.watch");
        js.DotNetReference.Should().BeOfType<DotNetObjectReference<StudioLiveUpdates>>();
        js.WatchToken.Should().NotBeNullOrWhiteSpace();
    }

    /// <summary>
    /// The watcher list in the browser is keyed on a string this side generates, and <c>unwatch</c> is
    /// given that same string back.
    /// </summary>
    /// <remarks>
    /// It cannot be keyed on the <see cref="DotNetObjectReference{TValue}" />: Blazor marshals one as an
    /// id and the browser materialises a fresh wrapper object per call, so a <c>Set</c> keyed on it could
    /// add and never remove - the document listener stayed attached for the life of the page and every
    /// closed circuit left another dead reference in it.
    /// </remarks>
    [Fact]
    public async Task The_watch_token_round_trips_from_watch_to_unwatch()
    {
        var js = new FakeJsRuntime();
        var updates = new StudioLiveUpdates(js, NullLogger<StudioLiveUpdates>.Instance, DatabaseLiveLogs.For());

        await updates.StartAsync(Interval, static _ => Task.CompletedTask, Token);

        string? token = js.WatchToken;
        token.Should().NotBeNullOrWhiteSpace();
        token.Should().MatchRegex("^[0-9a-f]{32}$", "the token is a Guid in 'N' format, which survives the round trip as text");

        await updates.DisposeAsync();

        js.UnwatchToken.Should().Be(token);
    }

    /// <summary>Two loops on one circuit are two watchers, and they are not keyed on the same thing.</summary>
    [Fact]
    public async Task Two_loops_take_two_different_tokens()
    {
        var first = new FakeJsRuntime();
        var second = new FakeJsRuntime();

        await using var one = new StudioLiveUpdates(first, NullLogger<StudioLiveUpdates>.Instance, DatabaseLiveLogs.For());
        await using var two = new StudioLiveUpdates(second, NullLogger<StudioLiveUpdates>.Instance, DatabaseLiveLogs.For());

        await one.StartAsync(Interval, static _ => Task.CompletedTask, Token);
        await two.StartAsync(Interval, static _ => Task.CompletedTask, Token);

        first.WatchToken.Should().NotBe(second.WatchToken);
    }

    /// <summary>
    /// A studio left open in a background tab stops querying entirely: that is the whole point of the
    /// visibility watch (plan D10).
    /// </summary>
    [Fact]
    public async Task A_hidden_tab_pauses_the_polling_and_showing_it_again_resumes_it()
    {
        var js = new FakeJsRuntime();
        await using var updates = new StudioLiveUpdates(js, NullLogger<StudioLiveUpdates>.Instance, DatabaseLiveLogs.For());

        TaskCompletionSource ticked = new(TaskCreationOptions.RunContinuationsAsynchronously);

        await updates.StartAsync(Interval, _ =>
        {
            ticked.TrySetResult();
            return Task.CompletedTask;
        }, Token);

        await ticked.Task.WaitAsync(Generous, Token);

        // Hidden: nothing more happens, however many intervals go by.
        updates.OnVisibilityChanged(true);
        updates.IsHidden.Should().BeTrue();

        ticked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task finished = await Task.WhenAny(ticked.Task, Task.Delay(Window, Token));
        finished.Should().NotBeSameAs(ticked.Task, "the loop must not tick while the tab is hidden");

        // Shown again: the next tick happens.
        updates.OnVisibilityChanged(false);
        await ticked.Task.WaitAsync(Generous, Token);
    }

    /// <summary>
    /// A circuit that lost its connection keeps its pages for a while. They read nothing then: nobody is there to read for. When a connection is back they read once the browser has answered over it, which is after the circuit was
    /// told who is there.
    /// </summary>
    [Fact]
    public async Task A_lost_connection_pauses_the_polling_and_its_return_resumes_it()
    {
        var connection = new StudioConnection();
        await connection.OnConnectionUpAsync(null!, Token);
        var js = new FakeJsRuntime();
        await using var updates = new StudioLiveUpdates(js, NullLogger<StudioLiveUpdates>.Instance, DatabaseLiveLogs.For(), connection);

        TaskCompletionSource ticked = new(TaskCreationOptions.RunContinuationsAsynchronously);

        await updates.StartAsync(Interval, _ =>
        {
            ticked.TrySetResult();
            return Task.CompletedTask;
        }, Token);

        await ticked.Task.WaitAsync(Generous, Token);

        await connection.OnConnectionDownAsync(null!, Token);
        int before = updates.TickCount;
        await Task.Delay(Window, Token);
        updates.TickCount.Should().BeLessThanOrEqualTo(before + 1, "only a tick that was already past the check may still end while nobody is connected");

        TaskCompletionSource<bool> isHidden = new(TaskCreationOptions.RunContinuationsAsynchronously);
        js.IsHidden = isHidden.Task;
        js.Calls.Should().NotContain("martenStudio.visibility.isHidden", "the first connection is the one the loop started on");
        before = updates.TickCount;
        ticked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await connection.OnConnectionUpAsync(null!, Token);
        await Task.Delay(Window, Token);
        updates.TickCount.Should().Be(before, "the browser has not answered yet");

        isHidden.SetResult(false);
        await ticked.Task.WaitAsync(Generous, Token);
        js.Calls.Count(static x => x == "martenStudio.visibility.isHidden").Should().Be(1, "each connection is asked once");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_browser_that_could_not_be_asked_after_a_reconnect_is_asked_again(bool itNeverAnswers)
    {
        var connection = new StudioConnection();
        await connection.OnConnectionUpAsync(null!, Token);
        var js = new FakeJsRuntime();
        await using var updates = new StudioLiveUpdates(js, NullLogger<StudioLiveUpdates>.Instance, DatabaseLiveLogs.For(), connection) { AnswerLimit = Interval };
        js.IsHidden = itNeverAnswers ? new TaskCompletionSource<bool>().Task : Task.FromException<bool>(new TaskCanceledException());
        await connection.OnConnectionDownAsync(null!, Token);
        TaskCompletionSource ticked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await updates.StartAsync(Interval, _ =>
        {
            ticked.TrySetResult();
            return Task.CompletedTask;
        }, Token);
        await connection.OnConnectionUpAsync(null!, Token);
        await AskedAsync(js);
        await Task.Delay(Window, Token);
        ticked.Task.IsCompleted.Should().BeFalse("the browser has not said whether anybody is looking");

        js.IsHidden = Task.FromResult(false);

        await ticked.Task.WaitAsync(Generous, Token);
    }

    [Fact]
    public async Task A_tab_that_is_hidden_after_a_reconnect_is_asked_once_and_polls_when_it_is_shown()
    {
        var connection = new StudioConnection();
        await connection.OnConnectionUpAsync(null!, Token);
        var js = new FakeJsRuntime();
        await using var updates = new StudioLiveUpdates(js, NullLogger<StudioLiveUpdates>.Instance, DatabaseLiveLogs.For(), connection);
        js.IsHidden = Task.FromResult(true);
        await connection.OnConnectionDownAsync(null!, Token);
        TaskCompletionSource ticked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await updates.StartAsync(Interval, _ =>
        {
            ticked.TrySetResult();
            return Task.CompletedTask;
        }, Token);
        await connection.OnConnectionUpAsync(null!, Token);
        await AskedAsync(js);
        await Task.Delay(Window, Token);
        ticked.Task.IsCompleted.Should().BeFalse("nobody is looking");
        js.Calls.Count(static x => x == "martenStudio.visibility.isHidden").Should().Be(1, "the browser says itself when the tab is shown");

        updates.OnVisibilityChanged(isHidden: false);

        await ticked.Task.WaitAsync(Generous, Token);
    }

    /// <summary>The answer and the browser's own news of the tab reach the studio on two threads, and a question may run into its limit long after a later one was answered.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task An_answer_does_not_replace_what_was_heard_since_the_question(bool itAnswers, bool theVisitorActs)
    {
        var js = new FakeJsRuntime();
        await using var updates = new StudioLiveUpdates(js, NullLogger<StudioLiveUpdates>.Instance, DatabaseLiveLogs.For()) { AnswerLimit = itAnswers ? Generous : Window };
        TaskCompletionSource<bool> answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        js.IsHidden = answer.Task;
        Task<bool> question = updates.ReadIsHiddenAsync(Token);

        if (theVisitorActs)
        {
            updates.TakeAsShown();
        }
        else
        {
            updates.OnVisibilityChanged(isHidden: false);
        }

        if (itAnswers)
        {
            answer.SetResult(true);
        }

        (await question.WaitAsync(Generous, Token)).Should().BeFalse();
        updates.IsHidden.Should().BeFalse("the tab was shown after the question was asked");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Of_two_questions_the_answer_to_the_newer_one_counts(bool theNewerIsAnsweredFirst)
    {
        var js = new FakeJsRuntime();
        await using var updates = new StudioLiveUpdates(js, NullLogger<StudioLiveUpdates>.Instance, DatabaseLiveLogs.For());
        TaskCompletionSource<bool> toTheOlder = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> toTheNewer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        js.IsHidden = toTheOlder.Task;
        Task<bool> older = updates.ReadIsHiddenAsync(Token);
        js.IsHidden = toTheNewer.Task;
        Task<bool> newer = updates.ReadIsHiddenAsync(Token);

        if (theNewerIsAnsweredFirst)
        {
            toTheNewer.SetResult(false);
            await newer.WaitAsync(Generous, Token);
            toTheOlder.SetResult(true);
            await older.WaitAsync(Generous, Token);
        }
        else
        {
            toTheOlder.SetResult(true);
            await older.WaitAsync(Generous, Token);
            toTheNewer.SetResult(false);
            await newer.WaitAsync(Generous, Token);
        }

        updates.IsHidden.Should().BeFalse();
    }

    private static async Task AskedAsync(FakeJsRuntime js)
    {
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(Token);
        limit.CancelAfter(Generous);

        while (!js.Calls.Contains("martenStudio.visibility.isHidden"))
        {
            await Task.Delay(5, limit.Token);
        }
    }

    /// <summary>
    /// A tick that throws is a value, not an unhandled exception: it is kept, it is reported, and the
    /// loop carries on so that a database which comes back is rendered by the next tick.
    /// </summary>
    [Fact]
    public async Task A_failing_tick_is_reported_as_a_value_and_does_not_stop_the_loop()
    {
        var js = new FakeJsRuntime();
        await using var updates = new StudioLiveUpdates(js, NullLogger<StudioLiveUpdates>.Instance, DatabaseLiveLogs.For());

        List<string> reported = [];
        updates.Failed += exception =>
        {
            reported.Add(exception.Message);
            return Task.CompletedTask;
        };

        // Ticked by hand only: at the 25 ms interval the timer's own tick raced TickNowAsync under a loaded
        // full-suite run and reported the failure twice.
        bool throwNext = true;
        await updates.StartAsync(TimeSpan.FromHours(1), _ => throwNext
            ? Task.FromException(new InvalidOperationException("the database went away"))
            : Task.CompletedTask, Token);

        await updates.TickNowAsync(Token);

        reported.Should().ContainSingle().Which.Should().Be("the database went away");
        updates.LastError.Should().BeOfType<InvalidOperationException>();

        throwNext = false;
        await updates.TickNowAsync(Token);

        updates.LastError.Should().BeNull("a tick that worked clears the last failure");
    }

    /// <summary>
    /// The browser holds a reference to this object; not giving it back pins the whole component graph
    /// behind it for the life of the process.
    /// </summary>
    [Fact]
    public async Task Disposing_unwatches_the_tab_and_stops_the_loop()
    {
        var js = new FakeJsRuntime();
        var updates = new StudioLiveUpdates(js, NullLogger<StudioLiveUpdates>.Instance, DatabaseLiveLogs.For());

        var ticked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await updates.StartAsync(Interval, _ =>
        {
            ticked.TrySetResult();
            return Task.CompletedTask;
        }, Token);

        await ticked.Task.WaitAsync(Generous, Token);

        await updates.DisposeAsync();

        js.Unwatched.Should().BeTrue();
        updates.IsRunning.Should().BeFalse();

        int after = updates.TickCount;
        await Task.Delay(Window, Token);
        updates.TickCount.Should().Be(after, "the loop is cancelled on dispose");
    }

    /// <summary>
    /// Prerendering has no JavaScript at all. Polling then simply never pauses, which is the safe way
    /// round: a page that shows stale numbers is worse than one that queries too often.
    /// </summary>
    [Fact]
    public async Task JavaScript_being_unavailable_does_not_stop_the_page_from_polling()
    {
        var js = new FakeJsRuntime
        {
            Failure = new InvalidOperationException(
                "JavaScript interop calls cannot be issued at this time. This is because the component is being statically rendered.")
        };

        await using var updates = new StudioLiveUpdates(js, NullLogger<StudioLiveUpdates>.Instance, DatabaseLiveLogs.For());

        var ticked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await updates.StartAsync(Interval, _ =>
        {
            ticked.TrySetResult();
            return Task.CompletedTask;
        }, Token);

        await ticked.Task.WaitAsync(Generous, Token);
        updates.IsHidden.Should().BeFalse();
    }

    [Fact]
    public async Task A_tab_that_starts_hidden_is_known_to_be_hidden()
    {
        var js = new FakeJsRuntime { StartsHidden = true };
        await using var updates = new StudioLiveUpdates(js, NullLogger<StudioLiveUpdates>.Instance, DatabaseLiveLogs.For());

        await updates.StartAsync(Interval, static _ => Task.CompletedTask, Token);

        updates.IsHidden.Should().BeTrue();
    }
}

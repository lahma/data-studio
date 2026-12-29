using Microsoft.AspNetCore.Components.Server.Circuits;

namespace DataStudio.Services;

/// <summary>
/// Whether this circuit has a browser at the other end: down from the moment its connection is lost until one returns, and how often one came.
/// </summary>
/// <remarks>
/// A circuit without a connection is kept for a while, with its pages. Nothing polls then (<see cref="StudioLiveUpdates" />): nobody is there to read for, and what a page drew meanwhile would be shown before the policy that
/// opens the studio was asked again (<see cref="IStudioAdmission" />). A connection that returns is counted before the circuit is told who came with it, so a loop first asks the browser something: the answer comes after that. On a circuit of the host's own that never draws the studio it is a flag nobody reads.
/// </remarks>
internal sealed class StudioConnection : CircuitHandler
{
    private volatile bool down;
    private int connections;

    /// <summary>Whether the connection is lost.</summary>
    public bool IsDown => down;

    /// <summary>How many connections the circuit has had, the present one included: 0 only where there is no circuit.</summary>
    public int Connections => Volatile.Read(ref connections);

    /// <inheritdoc />
    public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        down = true;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref connections);
        down = false;
        return Task.CompletedTask;
    }
}

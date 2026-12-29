using DataStudio.Services;

namespace DataStudio.Marten.Tests.Support;

/// <summary>
/// The answer to the policy that opens the studio in a component test about anything else: yes, at once. A bUnit context has no endpoints, so the real <see cref="StudioAdmission" /> would find no policy and admit nobody; the tests about
/// it, over the endpoints of a mapped host, are <c>OpeningPolicyInTheCircuitTests</c> in the Kafka module's suite.
/// </summary>
internal sealed class EveryoneIsAdmitted : IStudioAdmission
{
    /// <summary>What the services hear: set to <see langword="false" />, the visitor is no longer admitted.</summary>
    public bool StillAdmitted { get; set; } = true;

    /// <inheritdoc />
    public ValueTask<bool> AdmitsAsync(Type? page, CancellationToken cancellationToken) => ValueTask.FromResult(true);

    /// <inheritdoc />
    public ValueTask<bool> StillAdmitsAsync(CancellationToken cancellationToken) => ValueTask.FromResult(StillAdmitted);
}

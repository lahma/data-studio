using DataStudio.Internal;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace DataStudio.Services;

/// <summary>Whether the visitor of this circuit may have the studio: what <c>StudioRoutes</c> asks before it creates anything, and every service that reads or acts for the visitor before it does.</summary>
internal interface IStudioAdmission
{
    /// <summary>Whether the policy that opens the studio admits the visitor to <paramref name="page" />. It never throws: a policy that cannot answer has admitted nobody.</summary>
    /// <param name="page">The page's component, or <see langword="null" /> for an address that no page has.</param>
    /// <param name="cancellationToken">Cancelled when nobody waits for the answer any more.</param>
    ValueTask<bool> AdmitsAsync(Type? page, CancellationToken cancellationToken);

    /// <summary>
    /// Whether the visitor may have the studio now: the answer to the last <see cref="AdmitsAsync" />, or, when the visitor changed since or that question is still open, the answer about who it is now. A cancellation of the caller's token
    /// propagates.
    /// </summary>
    /// <remarks>
    /// A refusal takes the page away with the render that follows it. It belongs in front of the operation as well (hard rule 5): the authorization service of each module and <see cref="StudioActivity" /> ask it first. Outside a circuit, where nothing has opened the studio, there is nothing to ask and the answer is yes.
    /// </remarks>
    /// <param name="cancellationToken">Cancelled when the caller's operation is.</param>
    ValueTask<bool> StillAdmitsAsync(CancellationToken cancellationToken);
}

/// <summary>
/// The policy that opens the studio (D5, layer 1), asked in the circuit: the visitor may have what a request for the studio's own endpoints would be answered with.
/// </summary>
/// <remarks>
/// <para>
/// <c>UseAuthorization</c> asks it on a request, and a circuit outlives its requests: its visitor can change while it is open, and who that is now only the circuit knows.
/// </para>
/// <para>
/// <b>It is read off the finished endpoints</b>, so it does not matter how the host said it: <see cref="DataStudioOptions.AuthorizationPolicy" />, <c>RequireAuthorization()</c> on what <c>MapDataStudio()</c> returns or on a group above it, or
/// the <c>FallbackPolicy</c>. <c>AllowAnonymous()</c> admits everyone, as it does in the middleware. Both the studio's circuit endpoints and the page's own have to admit the visitor.
/// </para>
/// <para>
/// <b>Where nothing is stated, nobody is admitted.</b> The startup guard refuses such a mapping, and one it cannot see (mapped after the application started) is held to the same rule here.
/// </para>
/// <para>
/// <b>The visitor is the circuit's</b> (<see cref="AuthenticationStateProvider" />). There is no request to authenticate and none to hand on: the policy's schemes are not run, and a handler gets no resource, where the middleware gives it the
/// <c>HttpContext</c>.
/// </para>
/// <para>
/// An answer is kept for as long as the visitor is the same, by what was stated, so that the pages of a studio with one policy cost one question. A policy that threw has given no answer, and is asked again. The provider says when the
/// visitor changes, and this service listens to it itself: it lives as long as the circuit, and the router that asks it may not.
/// </para>
/// <para>
/// <b>One question at a time.</b> A handler may use a scoped service of the host's that allows one operation at a time, as a <c>DbContext</c> does. Whoever asks while a question is open waits for it, and then finds its answer kept, or asks about the
/// next visitor.
/// </para>
/// </remarks>
internal sealed partial class StudioAdmission : IStudioAdmission, IDisposable
{
    /// <summary>One visitor, and what the policies answered about them. The list is read and written only by whoever holds <see cref="asking" />.</summary>
    private sealed class Visitor
    {
        public List<(object[] Stated, bool Admitted)> Answers { get; } = [];
    }

    /// <summary>What <c>StudioRoutes</c> asked: the page and the visitor, and the answer once there is one.</summary>
    private sealed record Question(Type? Page, Visitor Visitor, bool? Admitted);

    private readonly AuthenticationStateProvider authenticationStateProvider;
    private readonly StudioConnection connection;
    private readonly ILogger<StudioAdmission> logger;
    private readonly EndpointDataSource? endpoints;
    private readonly IAuthorizationPolicyProvider? policyProvider;
    private readonly IAuthorizationService? authorizationService;

    /// <summary>Not disposed: its wait handle is never created, so it holds nothing unmanaged, and a question still open when the circuit ends must be able to release it.</summary>
    private readonly SemaphoreSlim asking = new(1, 1);

    private volatile Visitor current = new();

    private volatile Question? last;

    /// <summary>Creates the admission of one circuit.</summary>
    /// <param name="authenticationStateProvider">Who is asking.</param>
    /// <param name="connection">Whether this scope is a circuit.</param>
    /// <param name="logger">Where event 9233 goes.</param>
    /// <param name="endpoints">The application's finished endpoints.</param>
    /// <param name="policyProvider">The host's policies.</param>
    /// <param name="authorizationService">The host's policy evaluator.</param>
    public StudioAdmission(
        AuthenticationStateProvider authenticationStateProvider,
        StudioConnection connection,
        ILogger<StudioAdmission> logger,
        EndpointDataSource? endpoints = null,
        IAuthorizationPolicyProvider? policyProvider = null,
        IAuthorizationService? authorizationService = null)
    {
        this.authenticationStateProvider = authenticationStateProvider;
        this.connection = connection;
        this.logger = logger;
        this.endpoints = endpoints;
        this.policyProvider = policyProvider;
        this.authorizationService = authorizationService;

        authenticationStateProvider.AuthenticationStateChanged += OnVisitorChanged;
    }

    /// <inheritdoc />
    public void Dispose() => authenticationStateProvider.AuthenticationStateChanged -= OnVisitorChanged;

    /// <summary>The visitor signed in or out, or the circuit was reconnected, which names its visitor anew: no answer holds any more. The provider raises this on any thread.</summary>
    private void OnVisitorChanged(Task<AuthenticationState> visitor) => current = new();

    /// <inheritdoc />
    public async ValueTask<bool> AdmitsAsync(Type? page, CancellationToken cancellationToken)
    {
        Question question = new(page, current, null);
        last = question;

        bool admitted;
        try
        {
            admitted = await AnswerAsync(question, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The circuit ended: nobody waits for the answer.
            return false;
        }

        // Unless another question was asked meanwhile.
        Interlocked.CompareExchange(ref last, question with { Admitted = admitted }, question);
        return admitted;
    }

    /// <inheritdoc />
    public ValueTask<bool> StillAdmitsAsync(CancellationToken cancellationToken)
    {
        Visitor visitor = current;

        if (last is not { } asked)
        {
            return connection.Connections == 0 ? ValueTask.FromResult(true) : AnswerAsync(new Question(null, visitor, null), cancellationToken);
        }

        return asked.Visitor == visitor && asked.Admitted is { } admitted
            ? ValueTask.FromResult(admitted)
            : AnswerAsync(asked with { Visitor = visitor }, cancellationToken);
    }

    private async ValueTask<bool> AnswerAsync(Question question, CancellationToken cancellationToken)
    {
        await asking.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            bool circuitIsMapped = false;
            bool pageIsMapped = question.Page is null;

            foreach (Endpoint endpoint in endpoints?.Endpoints ?? [])
            {
                if (endpoint.Metadata.GetMetadata<StudioEndpointMarker>() is not { } marker)
                {
                    continue;
                }

                if (!marker.IsPage)
                {
                    circuitIsMapped = true;
                }
                else if (question.Page is not null && endpoint.Metadata.GetMetadata<ComponentTypeMetadata>()?.Type == question.Page)
                {
                    pageIsMapped = true;
                }
                else
                {
                    continue;
                }

                if (!await AdmitsAsync(endpoint, question.Visitor, cancellationToken).ConfigureAwait(false))
                {
                    return false;
                }
            }

            return circuitIsMapped && pageIsMapped;
        }
        finally
        {
            asking.Release();
        }
    }

    private async ValueTask<bool> AdmitsAsync(Endpoint endpoint, Visitor visitor, CancellationToken cancellationToken)
    {
        if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            return true;
        }

        object[] stated = [.. endpoint.Metadata.Where(StudioEndpointPolicy.IsStatement)];
        foreach ((object[] Stated, bool Admitted) answer in visitor.Answers)
        {
            if (answer.Stated.SequenceEqual(stated))
            {
                return answer.Admitted;
            }
        }

        if (await AskAsync(endpoint, cancellationToken).ConfigureAwait(false) is not { } admitted)
        {
            return false;
        }

        visitor.Answers.Add((stated, admitted));
        return admitted;
    }

    /// <summary>The host's policy about the circuit's visitor, or <see langword="null" /> when it could not answer.</summary>
    private async ValueTask<bool?> AskAsync(Endpoint endpoint, CancellationToken cancellationToken)
    {
        if (policyProvider is null || authorizationService is null)
        {
            return false;
        }

        try
        {
            if (await StudioEndpointPolicy.OfAsync(policyProvider, endpoint).ConfigureAwait(false) is not { } policy)
            {
                return false;
            }

            AuthenticationState visitor = await authenticationStateProvider.GetAuthenticationStateAsync().ConfigureAwait(false);
            return (await authorizationService.AuthorizeAsync(visitor.User, resource: null, policy).ConfigureAwait(false)).Succeeded;
        }
        catch (Exception exception)
        {
            // A circuit that ended while its policy was asked (a handler's scoped service is disposed with it) is not a policy that failed.
            cancellationToken.ThrowIfCancellationRequested();
            OpeningPolicyFailed(logger, exception);
            return null;
        }
    }

    [LoggerMessage(EventId = 9233, Level = LogLevel.Warning, Message = "The policy that opens Data Studio could not be asked in a circuit, so the visitor is not admitted")]
    private static partial void OpeningPolicyFailed(ILogger logger, Exception exception);
}

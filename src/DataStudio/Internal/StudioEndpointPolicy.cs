using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace DataStudio.Internal;

/// <summary>
/// The policy of an endpoint, read off its metadata as <c>UseAuthorization</c> reads it, for the two places where the studio decides without the middleware: a file of the host's that it forwards
/// (<see cref="StudioEndpointMapper" />) and a circuit (<see cref="Services.StudioAdmission" />).
/// </summary>
internal static class StudioEndpointPolicy
{
    /// <summary>
    /// What <paramref name="endpoint" /> states, combined: its <see cref="IAuthorizeData" />, its policies, and the requirements an attribute states about itself. When it states nothing, or there is no endpoint, the
    /// <c>FallbackPolicy</c>, and <see langword="null" /> when the host has none. It says nothing about <see cref="IAllowAnonymous" />, which wins over all of it and is the caller's to look for first.
    /// </summary>
    /// <param name="provider">The host's policies.</param>
    /// <param name="endpoint">The endpoint, or <see langword="null" /> for a request no endpoint answers.</param>
    public static async Task<AuthorizationPolicy?> OfAsync(IAuthorizationPolicyProvider provider, Endpoint? endpoint)
    {
        ArgumentNullException.ThrowIfNull(provider);

        if (!IsStatedBy(endpoint))
        {
            return await provider.GetFallbackPolicyAsync().ConfigureAwait(false);
        }

        AuthorizationPolicy? policy = await AuthorizationPolicy.CombineAsync(
            provider,
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>(),
            endpoint.Metadata.GetOrderedMetadata<AuthorizationPolicy>()).ConfigureAwait(false);

        // As the .NET 8+ middleware does: the requirements an attribute states about itself join the policy.
        IAuthorizationRequirement[] requirements =
            [.. endpoint.Metadata.GetOrderedMetadata<IAuthorizationRequirementData>().SelectMany(static x => x.GetRequirements())];
        if (requirements.Length == 0)
        {
            return policy;
        }

        AuthorizationPolicy stated = new AuthorizationPolicyBuilder().AddRequirements(requirements).Build();
        return policy is null ? stated : AuthorizationPolicy.Combine(policy, stated);
    }

    /// <summary>Whether <paramref name="endpoint" /> states who may have it. Allowing anonymous is not counted.</summary>
    /// <param name="endpoint">The endpoint.</param>
    public static bool IsStatedBy([NotNullWhen(true)] Endpoint? endpoint) => endpoint is not null && endpoint.Metadata.Any(IsStatement);

    /// <summary>Whether one piece of an endpoint's metadata is part of what it states about who may have it.</summary>
    /// <param name="metadata">The piece of metadata.</param>
    public static bool IsStatement(object metadata) => metadata is IAuthorizeData or AuthorizationPolicy or IAuthorizationRequirementData;
}

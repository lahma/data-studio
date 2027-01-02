using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace DataStudio;

/// <summary>A visitor nobody has signed in.</summary>
internal sealed class AnonymousVisitor : AuthenticationStateProvider
{
    public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
        Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity())));
}

/// <summary>A visitor signed in under a name, which is what the audit records.</summary>
internal sealed class NamedVisitor(string name) : AuthenticationStateProvider
{
    public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
        Task.FromResult(new AuthenticationState(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], "test"))));
}

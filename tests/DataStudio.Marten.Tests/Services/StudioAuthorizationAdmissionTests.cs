using DataStudio.Database.Services;
using DataStudio.Marten.Services;
using DataStudio.Marten.Tests.Support;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DataStudio.Marten.Tests.Services;

/// <summary>
/// The scope of the policy that opens the studio (D5, layer 1) in the database modules' services: every question about a source asks first whether the studio is still open to the visitor, whether or not the module has a policy of its own.
/// The policy itself, in a circuit, is <c>OpeningPolicyInTheCircuitTests</c> in the Kafka module's suite.
/// </summary>
public class StudioAuthorizationAdmissionTests
{
    private static readonly StudioScope Scope = new("default", "primary", "acme");

    private static CancellationToken Token => Xunit.TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(null)]
    [InlineData("Visitors")]
    public async Task A_visitor_who_is_not_admitted_any_more_may_reach_no_source(string? storePolicy)
    {
        EveryoneIsAdmitted admission = new();
        TestStoreAuthorizationService policies = new();
        StudioAuthorization authorization = new(
            MartenSettings.Of(Options.Create(new MartenOptions { StoreAuthorizationPolicy = storePolicy })),
            MartenDescriptor.Instance,
            policies,
            new TestAuthenticationStateProvider(),
            admission,
            NullLogger<StudioAuthorization>.Instance);
        (await authorization.RefusedByAsync(Scope, nameof(StudioCapability.DeleteDocuments), Token)).Should().BeNull();
        (await authorization.FilterAsync([Scope], static x => x, cancellationToken: Token)).Should().ContainSingle();
        policies.Calls.Clear();

        admission.StillAdmitted = false;

        (await authorization.IsAuthorizedAsync(Scope, cancellationToken: Token)).Should().BeFalse();
        (await authorization.IsAuthorizedAsync(Scope, StudioCapability.DeleteDocuments, Token)).Should().BeFalse();
        (await authorization.RefusedByAsync(Scope, nameof(StudioCapability.DeleteDocuments), Token)).Should().Be(StudioPolicyKind.Scope);
        (await authorization.FilterAsync([Scope], static x => x, cancellationToken: Token)).Should().BeEmpty();
        (await authorization.FilterOrThrowAsync([Scope], static x => x, cancellationToken: Token)).Should().BeEmpty();
        policies.Calls.Should().BeEmpty("the module's policy decides among the visitors the studio is open to");
    }

    [Fact]
    public async Task The_tenants_of_a_database_are_listed_for_nobody_else_either()
    {
        FakeStudioSourceProvider sources = new FakeStudioSourceProvider().WithSource("default", "primary").WithTenants("default", "primary", "acme");
        EveryoneIsAdmitted admission = new();
        StudioScopeCatalog catalog = new(
            sources,
            new StudioAuthorization(
                MartenSettings.Of(Options.Create(new MartenOptions())),
                MartenDescriptor.Instance,
                new TestStoreAuthorizationService(),
                new TestAuthenticationStateProvider(),
                admission,
                NullLogger<StudioAuthorization>.Instance),
            NullLogger<StudioScopeCatalog>.Instance);
        (await catalog.DescribeAsync("default", "primary", Token)).Tenants.Ids.Should().Equal("acme");

        admission.StillAdmitted = false;

        (await catalog.DescribeAsync("default", "primary", Token)).Tenants.Ids.Should().BeEmpty();
    }
}

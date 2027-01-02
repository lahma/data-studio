using DataStudio.Marten.Tests.Conventions;

namespace DataStudio.Marten.Tests;

/// <summary>
/// Snapshots the whole public surface of the shipped package.
/// </summary>
/// <remarks>
/// <para>
/// The surface is meant to be three static classes, two classes and two records (AGENTS.md hard rule 7).
/// Anything else appearing in the baseline is a mistake rather than a feature: everything a consumer can
/// bind to is everything this project has to keep working, and an internal data seam is what keeps that
/// small (D12).
/// </para>
/// <para>
/// A failure here is not automatically a bug. Run the test, open the <c>.received.txt</c> beside the
/// <c>.verified.txt</c>, read the diff line by line, say in the pull request what moved and why, and only
/// then accept the new baseline. Never hand-edit the baseline.
/// </para>
/// </remarks>
public class PublicApiTest
{
    [Fact]
    public void The_public_api_has_not_changed_unintentionally()
    {
        Baseline.Verify("Verify/PublicApiTest_DataStudioMarten.txt", PublicSurface.Of(typeof(MartenOptions).Assembly));
    }

    /// <summary>
    /// The store kit's baseline (3.0): <c>DataStudio.JasperFx</c> has no public type - everything in it is internal, shared with the store modules built on it, and its Razor components are
    /// the studio's UI, which the baseline leaves out (D20) - so the generator writes nothing at all. That is asserted as text, with no baseline: an empty
    /// <c>.verified.txt</c> would tell a reviewer nothing. The database kit's is asserted the same way in the Postgres module's suite. A public type appearing here is a mistake, not a feature.
    /// </summary>
    [Fact]
    public void The_store_kit_public_api_is_empty()
    {
        var assembly = typeof(DataStudio.StoreKit.StoreKitAssembly).Assembly;

        PublicSurface.Of(assembly).Should().BeNullOrWhiteSpace("the kit's surface is the empty one: a public type here would be an API nobody designed");
        PublicSurface.Types(assembly).Should().BeEmpty("the kit is internal to the packages built on it");
    }
}

using DataStudio.Marten.Tests.Conventions;

namespace DataStudio.Fisher.Tests;

/// <summary>
/// Snapshots the whole public surface of the Fisher module (AGENTS.md hard rule 7): the registration (<c>AddFisher</c>), its options, its capabilities and the resource an authorization
/// handler is shown. Anything else appearing in the baseline is a mistake rather than a feature (D12).
/// </summary>
/// <remarks>
/// A failure here is not automatically a bug. Run the test, open the <c>.received.txt</c> beside the <c>.verified.txt</c>, read the diff line by line, say in the pull request what
/// moved and why, and only then accept the new baseline. Never hand-edit the baseline.
/// </remarks>
public class PublicApiTest
{
    [Fact]
    public void The_public_api_has_not_changed_unintentionally()
    {
        Baseline.Verify("Verify/PublicApiTest_DataStudioFisher.txt", PublicSurface.Of(typeof(FisherOptions).Assembly));
    }

    /// <summary>The public types by name, so an extra one fails with its name rather than a diff.</summary>
    [Fact]
    public void The_public_types_are_the_registration_the_options_the_capabilities_and_the_resource()
    {
        PublicSurface.Types(typeof(FisherOptions).Assembly).Should().Equal(
            "DataStudio.Fisher.FisherCapabilities",
            "DataStudio.Fisher.FisherOptions",
            "DataStudio.Fisher.FisherStoreResource",
            "DataStudio.FisherDataStudioBuilderExtensions");
    }
}

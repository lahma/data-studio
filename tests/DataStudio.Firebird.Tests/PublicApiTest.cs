using DataStudio.Marten.Tests.Conventions;

namespace DataStudio.Firebird.Tests;

/// <summary>
/// Snapshots the whole public surface of the Firebird module (AGENTS.md hard rule 7): the registration (<c>AddFirebird</c>), its options and capabilities, the resource an authorization
/// handler is shown, and the two inbound types a host implements or builds to list its own databases (<c>IFirebirdDatabaseSource</c>, and <c>FirebirdOptions.AddDatabaseSource</c>'s). Anything
/// else appearing in the baseline is a mistake rather than a feature (D12).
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
        Baseline.Verify("Verify/PublicApiTest_DataStudioFirebird.txt", PublicSurface.Of(typeof(FirebirdOptions).Assembly));
    }

    /// <summary>The public types by name, so an extra one fails with its name rather than a diff.</summary>
    [Fact]
    public void The_public_types_are_the_registration_the_options_the_capabilities_the_resource_and_the_database_source()
    {
        PublicSurface.Types(typeof(FirebirdOptions).Assembly).Should().Equal(
            "DataStudio.Firebird.FirebirdCapabilities",
            "DataStudio.Firebird.FirebirdOptions",
            "DataStudio.Firebird.FirebirdResource",
            "DataStudio.Firebird.IFirebirdDatabaseSource",
            "DataStudio.FirebirdDataStudioBuilderExtensions");
    }
}

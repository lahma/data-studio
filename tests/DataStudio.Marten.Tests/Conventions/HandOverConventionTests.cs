using System.Text.RegularExpressions;

namespace DataStudio.Marten.Tests.Conventions;

/// <summary>
/// A page hands the visitor a copy or a file through <c>StudioHandOver</c>, which asks first whether the studio is still open to them, and never by calling the browser itself. The Kafka module's export is the one other sender: its service
/// asks the capability and every policy again right before the file is sent (D45).
/// </summary>
public class HandOverConventionTests
{
    private static readonly Regex Call = new("\"martenStudio\\.(?:clipboard|download)\\.(\\w+)\"", RegexOptions.Compiled, TimeSpan.FromSeconds(5));

    [Fact]
    public void Only_the_shells_hand_over_and_the_kafka_export_send_the_browser_a_copy_or_a_file()
    {
        string[] files = [.. Directory.EnumerateFiles(RepositoryRoot.Combine("src"), "*", SearchOption.AllDirectories)
            .Where(static x => x.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || x.EndsWith(".razor", StringComparison.OrdinalIgnoreCase))
            .Where(static x => !SourceScanner.Relative(x).Split('/').Any(static part => part is "bin" or "obj"))];

        files.SelectMany(static file => Call.Matches(File.ReadAllText(file)).Select(match => SourceScanner.Relative(file) + ": " + match.Groups[1].Value))
            .Order(StringComparer.Ordinal)
            .Should().Equal(
                "src/DataStudio.Kafka/Components/Shared/KafkaExportMenu.razor: stream",
                "src/DataStudio/Services/StudioHandOver.cs: copyText",
                "src/DataStudio/Services/StudioHandOver.cs: text");
    }
}

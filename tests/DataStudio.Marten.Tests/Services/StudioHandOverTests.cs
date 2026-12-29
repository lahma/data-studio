using DataStudio.Marten.Tests.Projections;
using DataStudio.Marten.Tests.Support;
using DataStudio.Services;

namespace DataStudio.Marten.Tests.Services;

/// <summary>The scope of the policy that opens the studio (D5, layer 1) in what a page hands over beside the screen: a copy or a file is content the page already holds, and it goes to a visitor the studio is open to.</summary>
public class StudioHandOverTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_copy_or_a_file_reaches_the_browser_only_while_the_visitor_is_admitted(bool withToken)
    {
        CancellationToken token = withToken ? Xunit.TestContext.Current.CancellationToken : CancellationToken.None;
        EveryoneIsAdmitted admission = new();
        FakeJsRuntime browser = new();
        StudioHandOver handOver = new(admission, browser);
        await handOver.CopyTextAsync("text", token);
        await handOver.SaveTextAsync("file.json", "application/json", "{}", token);
        browser.Calls.Should().Equal("martenStudio.clipboard.copyText", "martenStudio.download.text");
        browser.Calls.Clear();

        admission.StillAdmitted = false;

        (await handOver.CopyTextAsync("text", token)).Should().BeFalse();
        (await handOver.SaveTextAsync("file.json", "application/json", "{}", token)).Should().BeFalse();
        browser.Calls.Should().BeEmpty();
    }
}

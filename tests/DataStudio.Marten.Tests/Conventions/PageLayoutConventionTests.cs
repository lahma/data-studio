using System.Text.RegularExpressions;

namespace DataStudio.Marten.Tests.Conventions;

/// <summary>
/// A page is drawn by the studio's own router and by no other, because it names a layout that draws nothing (<c>ForeignRouterLayout</c>). The <c>_Imports.razor</c> of each project's <c>Components/Pages</c> says so for every page below it, so a page
/// has to be in that folder, and neither it nor a folder between may name another layout.
/// </summary>
public class PageLayoutConventionTests
{
    private static readonly Regex RazorComment = new(@"@\*.*?\*@", RegexOptions.Compiled | RegexOptions.Singleline, TimeSpan.FromSeconds(5));
    private static readonly Regex LayoutDirective = new(@"^@layout\s+(\S+)", RegexOptions.Compiled | RegexOptions.Multiline, TimeSpan.FromSeconds(5));
    private static readonly Regex PageDirective = new(@"^@page """, RegexOptions.Compiled | RegexOptions.Multiline, TimeSpan.FromSeconds(5));

    [Fact]
    public void Every_page_names_the_layout_that_only_the_studios_own_router_draws_it_without()
    {
        string[] pages =
        [
            .. Directory.EnumerateFiles(RepositoryRoot.Combine("src"), "*.razor", SearchOption.AllDirectories)
                .Where(static file => PageDirective.IsMatch(WithoutComments(file)))
                .Select(SourceScanner.Relative)
                .Where(static page => !page.Split('/').Any(static x => x is "bin" or "obj")),
        ];
        pages.Should().HaveCountGreaterThan(30, "the scan finds the pages of the shell and of every module");

        List<string> problems = [];
        foreach (string page in pages)
        {
            string[] segments = page.Split('/');
            string imports = string.Join('/', [.. segments.Take(4), "_Imports.razor"]);
            if (segments is not ["src", _, "Components", "Pages", _, ..] || !File.Exists(RepositoryRoot.Combine(imports.Split('/'))))
            {
                problems.Add(page + " is not below a Components/Pages with an _Imports.razor");
                continue;
            }

            string[] files = [page, .. Enumerable.Range(4, segments.Length - 4).Select(x => string.Join('/', [.. segments.Take(x), "_Imports.razor"]))];
            string[] layouts =
            [
                .. files.Select(static x => RepositoryRoot.Combine(x.Split('/')))
                    .Where(File.Exists)
                    .SelectMany(static x => LayoutDirective.Matches(WithoutComments(x)).Select(static m => m.Groups[1].Value)),
            ];
            if (layouts is not ["DataStudio.Components.Layout.ForeignRouterLayout"])
            {
                problems.Add(page + " names " + (layouts.Length == 0 ? "no layout" : string.Join(", ", layouts)));
            }
        }

        problems.Should().BeEmpty();
    }

    private static string WithoutComments(string file) => RazorComment.Replace(File.ReadAllText(file), string.Empty);
}

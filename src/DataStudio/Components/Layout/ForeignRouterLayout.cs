using Microsoft.AspNetCore.Components;

namespace DataStudio.Components.Layout;

/// <summary>
/// The layout that every page of the studio names, in the <c>_Imports.razor</c> of its <c>Pages</c> folder: what a router that is not the studio's draws for the page, which is nothing.
/// </summary>
/// <remarks>
/// The studio's own router (<c>StudioRoutes</c>) draws a page in <c>StudioLayout</c> and does not look at the layout it names. Any other router can know a page only because an application gave it the studio's assembly, and
/// draws it in this layout: a layout that does not draw its body is one whose page is never created, so none of the page's code runs. A studio page has its address, its policy and its shell only where <c>MapDataStudio()</c>
/// serves it.
/// </remarks>
internal sealed class ForeignRouterLayout : LayoutComponentBase;

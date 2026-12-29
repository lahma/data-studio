using System.Reflection;

using Bunit;

using DataStudio.Components;
using DataStudio.Kafka.Components.Pages;
using DataStudio.Kafka.Tests.Support;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace DataStudio.Kafka.Tests.Components;

/// <summary>
/// A page of the studio is drawn by the studio's own router and by no other. An application's router that was given the studio's assemblies knows the pages' templates, and draws nothing for them: the page is never created, so none of its code
/// runs, whoever the visitor is. <c>PageLayoutConventionTests</c> holds the pages of every module to the layout that says so.
/// </summary>
public class ForeignRouterTests
{
    /// <summary>The layout of the application whose router it is, with the application's own words around the page.</summary>
    private sealed class ApplicationLayout : LayoutComponentBase
    {
        /// <inheritdoc />
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, "The application's own");
            builder.AddContent(1, Body);
        }
    }

    /// <summary>Every component the renderer created.</summary>
    private sealed class RecordingActivator : IComponentActivator
    {
        public List<Type> Created { get; } = [];

        /// <inheritdoc />
        public IComponent CreateInstance(Type componentType)
        {
            Created.Add(componentType);
            return (IComponent) Activator.CreateInstance(componentType)!;
        }
    }

    private static Type[] PagesOf(Assembly assembly) =>
        [.. assembly.GetTypes().Where(static x => typeof(IComponent).IsAssignableFrom(x) && x.GetCustomAttributes<RouteAttribute>().Any())];

    private static KafkaHarness Harness(RecordingActivator activator) =>
        new(null, services => services.AddSingleton<IComponentActivator>(activator), [KafkaHarness.Primary], withHostModule: true);

    [Fact]
    public async Task An_applications_route_view_draws_nothing_of_a_studio_page_and_never_creates_it()
    {
        Type[] pages = [.. PagesOf(typeof(StudioRoutes).Assembly), .. PagesOf(typeof(KafkaOptions).Assembly)];
        pages.Should().HaveCountGreaterThan(5, "scanning nothing would pass for the wrong reason");

        foreach (Type page in pages)
        {
            RecordingActivator activator = new();
            using KafkaHarness harness = Harness(activator);
            await harness.Context.ReadyAsync();

            IRenderedComponent<RouteView> view = harness.Context.Render<RouteView>(parameters => parameters
                .Add(static x => x.RouteData, new RouteData(page, new Dictionary<string, object?>()))
                .Add(static x => x.DefaultLayout, typeof(ApplicationLayout)));

            view.Markup.Should().BeEmpty(page.Name + " is drawn by the studio's own router alone");
            activator.Created.Should().NotContain(page, "a page that is never created reads nothing");
        }
    }

    [Theory]
    [InlineData("host/page")]
    [InlineData("kafka/topic")]
    public async Task An_applications_router_finds_the_page_and_draws_nothing_of_it(string address)
    {
        RecordingActivator activator = new();
        using KafkaHarness harness = Harness(activator);
        await harness.Context.ReadyAsync();
        harness.Navigation.Simulate("http://localhost/" + address, intercepted: false);
        RouteData? found = null;

        IRenderedComponent<Router> router = harness.Context.Render<Router>(parameters => parameters
            .Add(static x => x.AppAssembly, typeof(KafkaOptions).Assembly)
            .Add(static x => x.AdditionalAssemblies, [typeof(FakeHostModule).Assembly])
            .Add(static x => x.Found, route =>
            {
                found = route;
                return builder =>
                {
                    builder.OpenComponent<RouteView>(0);
                    builder.AddComponentParameter(1, nameof(RouteView.RouteData), route);
                    builder.AddComponentParameter(2, nameof(RouteView.DefaultLayout), typeof(ApplicationLayout));
                    builder.CloseComponent();
                };
            }));

        found.Should().NotBeNull("the premise: the application's router knows the page");
        router.Markup.Should().BeEmpty();
        activator.Created.Should().NotContain(found!.PageType);
        harness.Context.Services.GetRequiredService<FakeHostProbe>().Bodies.Should().Be(0);
    }

    [Fact]
    public async Task The_studios_own_router_draws_the_same_page_in_the_studios_layout()
    {
        RecordingActivator activator = new();
        using KafkaHarness harness = Harness(activator);
        await harness.Context.ReadyAsync();
        harness.Navigation.Simulate("http://localhost/studio/kafka", intercepted: false);

        IRenderedComponent<StudioRoutes> routes = harness.Context.Render<StudioRoutes>();

        routes.Find(".ms-studio .ms-content h1").TextContent.Should().Be("Kafka topics");
        activator.Created.Should().Contain(typeof(KafkaHome));
    }
}

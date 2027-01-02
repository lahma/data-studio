using System.Net;

using Bunit;

using Confluent.Kafka;

using DataStudio.Components;
using DataStudio.Internal;
using DataStudio.Kafka.Components.Pages;
using DataStudio.Kafka.Services;
using DataStudio.Kafka.Tests.Support;
using DataStudio.Marten.Tests.Support;
using DataStudio.Postgres.Tests.Support;
using DataStudio.Services;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DataStudio.Kafka.Tests.Components;

/// <summary>
/// The scope of the policy that opens the studio (D5, layer 1): it is asked in the circuit too, when the circuit starts and whenever its visitor changes, and nothing of the studio exists for a visitor it does not admit - no layout, no module's own
/// component, no page. The policy is read off the endpoints of a host that is really mapped and started, so each test states it as a host does; <c>StudioRoutes</c> is rendered over them as a circuit renders it, for the visitor the test names.
/// </summary>
public class OpeningPolicyInTheCircuitTests
{
    private const string Policy = "studio";
    private const string Page = "http://localhost/studio/host/page";
    private const string KafkaPage = "http://localhost/studio/kafka";

    private static readonly (string, string) Admitted = ("role", "studio");

    private static CancellationToken Token => Xunit.TestContext.Current.CancellationToken;

    /// <summary>A question a host's own policy was asked, which stays open until the test answers it.</summary>
    private sealed record Question(string? Visitor, TaskCompletionSource<bool> Answer);

    /// <summary>A policy that takes its time: every question waits for the test.</summary>
    private sealed class HeldRequirement : AuthorizationHandler<HeldRequirement>, IAuthorizationRequirement
    {
        private TaskCompletionSource asked = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public List<Question> Questions { get; } = [];

        /// <summary>Returns once the policy was asked <paramref name="times" /> times. A question draws nothing, so a wait for a render would not see it.</summary>
        public async Task AskedAsync(int times)
        {
            while (true)
            {
                Task next = Volatile.Read(ref asked).Task;
                if (Questions.Count >= times)
                {
                    return;
                }

                await next.Bounded();
            }
        }

        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, HeldRequirement requirement)
        {
            Question question = new(context.User.Identity?.Name, new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously));
            Questions.Add(question);
            Interlocked.Exchange(ref asked, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).SetResult();
            if (await question.Answer.Task.Bounded())
            {
                context.Succeed(requirement);
            }
        }
    }

    /// <summary>A mapped and started host, and a circuit of its studio.</summary>
    private sealed class Rig : IAsyncDisposable
    {
        private readonly AsyncServiceScope scope;

        private Rig(WebApplication host)
        {
            Host = host;
            scope = host.Services.CreateAsyncScope();
            Harness = new KafkaHarness(
                null,
                services => services.AddSingleton<IStudioAdmission>(circuit => new StudioAdmission(
                    circuit.GetRequiredService<AuthenticationStateProvider>(),
                    circuit.GetRequiredService<StudioConnection>(),
                    Log.CreateFactory().CreateLogger<StudioAdmission>(),
                    host.Services.GetRequiredService<EndpointDataSource>(),
                    host.Services.GetRequiredService<IAuthorizationPolicyProvider>(),
                    scope.ServiceProvider.GetRequiredService<IAuthorizationService>())),
                [KafkaHarness.Primary],
                withHostModule: true);
        }

        public WebApplication Host { get; }

        public KafkaHarness Harness { get; }

        public CapturingLoggerProvider Log { get; } = new();

        public TestAuthenticationStateProvider Visitor => Harness.Visitor;

        public FakeHostProbe Page => Harness.Context.Services.GetRequiredService<FakeHostProbe>();

        public IReadOnlyList<string> ScrolledTo => ((RecordingScrollToLocationHash) Harness.Context.Services.GetRequiredService<IScrollToLocationHash>()).Refreshed;

        public int InterceptionAsked => ((RecordingNavigationInterception) Harness.Context.Services.GetRequiredService<INavigationInterception>()).Calls;

        public static async Task<Rig> StartAsync(
            Action<WebApplication> map,
            Action<AuthorizationOptions>? authorization = null,
            Action<DataStudioOptions>? shell = null,
            Action<IServiceCollection>? services = null)
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddDataStudio(shell).AddFakeHost().AddKafka(static options => options.AddCluster("primary", new ClientConfig { BootstrapServers = "127.0.0.1:1" }));
            builder.Services
                .AddAuthentication(TestAuthenticationHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(TestAuthenticationHandler.SchemeName, null);
            builder.Services.AddAuthorization(options =>
            {
                options.AddPolicy(Policy, static policy => policy.RequireClaim(Admitted.Item1, Admitted.Item2));
                options.AddPolicy("host-source", static policy => policy.RequireAssertion(static _ => true));
                authorization?.Invoke(options);
            });
            services?.Invoke(builder.Services);

            WebApplication host = builder.Build();
            map(host);
            await host.StartAsync(Token);
            return new Rig(host);
        }

        /// <summary>Starts the circuit at <paramref name="address" />.</summary>
        public async Task<IRenderedComponent<StudioRoutes>> OpenAsync(string address = OpeningPolicyInTheCircuitTests.Page)
        {
            await Harness.Context.ReadyAsync();
            Harness.Navigation.Simulate(address, intercepted: false);
            return Harness.Context.Render<StudioRoutes>();
        }

        public async ValueTask DisposeAsync()
        {
            Harness.Dispose();
            await scope.DisposeAsync();
            await Host.StopAsync(Token);
            await Host.DisposeAsync();
        }
    }

    private static void AssertThePageIsThere(IRenderedComponent<StudioRoutes> routes, string heading = "Host page") =>
        routes.WaitForAssertion(() =>
        {
            routes.Find("h1").TextContent.Should().Be(heading);
            routes.FindAll(".ms-sidebar").Should().ContainSingle("the page is in the studio's layout");
        });

    private static void AssertNothingOfTheStudioIsThere(IRenderedComponent<StudioRoutes> routes)
    {
        routes.WaitForAssertion(() => routes.Find("h1").TextContent.Should().Be("Not authorized"));
        routes.FindAll(".ms-sidebar, .ms-header, .ms-layout").Should().BeEmpty("the layout names the modules, the environment and the scope");
    }

    /// <summary>The ways a host states the policy, and one that is stated on a group above the studio.</summary>
    public static TheoryData<string> StatedBy => ["option", "builder", "builder, as a policy", "group", "fallback"];

    private static Task<Rig> StartStatedByAsync(string statedBy) => statedBy switch
    {
        "option" => Rig.StartAsync(static host => host.MapDataStudio(), shell: static options => options.AuthorizationPolicy = Policy),
        "builder" => Rig.StartAsync(static host => host.MapDataStudio().RequireAuthorization(Policy)),
        "builder, as a policy" => Rig.StartAsync(static host => host.MapDataStudio().RequireAuthorization(static policy => policy.RequireClaim(Admitted.Item1, Admitted.Item2))),
        "group" => Rig.StartAsync(static host => host.MapGroup("").RequireAuthorization(Policy).MapDataStudio()),
        _ => Rig.StartAsync(static host => host.MapDataStudio(), static options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireClaim(Admitted.Item1, Admitted.Item2).Build()),
    };

    [Theory]
    [MemberData(nameof(StatedBy))]
    public async Task A_visitor_the_policy_admits_has_the_studio(string statedBy)
    {
        await using Rig rig = await StartStatedByAsync(statedBy);
        rig.Visitor.SignIn("ada", Admitted);

        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync();

        AssertThePageIsThere(routes);
        rig.InterceptionAsked.Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(StatedBy))]
    public async Task A_visitor_the_policy_does_not_admit_starts_nothing_of_the_studio(string statedBy)
    {
        await using Rig rig = await StartStatedByAsync(statedBy);
        rig.Visitor.SignIn("eve");

        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync();

        AssertNothingOfTheStudioIsThere(routes);
        rig.Page.Bodies.Should().Be(0);
        rig.Page.AfterRenders.Should().Be(0);
        rig.Harness.Authorization.HostCalls.Should().BeEmpty("the module's own gate was not created either");
        rig.InterceptionAsked.Should().Be(0, "the links of the document are the browser's while nothing of the studio is there to follow them");
    }

    [Fact]
    public async Task An_address_no_page_has_is_held_to_the_policy_too()
    {
        await using Rig rig = await StartStatedByAsync("builder");

        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync("http://localhost/studio/no-such-page");

        AssertNothingOfTheStudioIsThere(routes);
    }

    [Fact]
    public async Task A_studio_that_allows_anonymous_is_everyones()
    {
        await using Rig rig = await Rig.StartAsync(static host => host.MapDataStudio().AllowAnonymous());

        AssertThePageIsThere(await rig.OpenAsync());
    }

    [Fact]
    public async Task Allowing_anonymous_wins_over_a_policy_as_it_does_on_a_request()
    {
        await using Rig rig = await Rig.StartAsync(static host => host.MapDataStudio().AllowAnonymous(), shell: static options => options.AuthorizationPolicy = Policy);

        AssertThePageIsThere(await rig.OpenAsync());
    }

    /// <summary>The startup guard refuses such a host, so it is taken out here: what is left is a mapping the guard could not see, made once the host had started.</summary>
    [Fact]
    public async Task Where_nothing_is_stated_nobody_is_admitted()
    {
        await using Rig rig = await Rig.StartAsync(
            static host => host.MapDataStudio(),
            services: static services => services.Remove(services.Single(static x => x.ImplementationType == typeof(StudioEndpointAuthorizationGuard))));
        rig.Visitor.SignIn("ada", Admitted);

        AssertNothingOfTheStudioIsThere(await rig.OpenAsync());
    }

    [Fact]
    public async Task Where_the_studio_is_not_mapped_nobody_is_admitted()
    {
        await using Rig rig = await Rig.StartAsync(static host => host.MapGet("/", static () => "the application").AllowAnonymous());
        rig.Visitor.SignIn("ada", Admitted);

        AssertNothingOfTheStudioIsThere(await rig.OpenAsync());
    }

    [Fact]
    public async Task The_page_goes_when_the_visitor_does_and_comes_back_with_them()
    {
        await using Rig rig = await StartStatedByAsync("option");
        rig.Visitor.SignIn("ada", Admitted);
        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync();
        AssertThePageIsThere(routes);

        rig.Visitor.SignOut();

        AssertNothingOfTheStudioIsThere(routes);
        rig.Page.Disposed.Should().Be(1, "a page that is still alive goes on reading");
        int afterRenders = rig.Page.AfterRenders;
        routes.Render();
        rig.Page.AfterRenders.Should().Be(afterRenders);

        rig.Visitor.SignIn("ada", Admitted);

        AssertThePageIsThere(routes);
        rig.Page.Bodies.Should().Be(2);
    }

    /// <summary>The router is a component, and the circuit outlives it: the next one asks about the visitor who is there then.</summary>
    [Fact]
    public async Task An_answer_is_about_its_visitor_whether_or_not_the_router_was_there_when_they_left()
    {
        await using Rig rig = await StartStatedByAsync("option");
        KafkaAuthorization kafka = rig.Harness.Context.Services.GetRequiredService<KafkaAuthorization>();
        rig.Visitor.SignIn("ada", Admitted);
        AssertThePageIsThere(await rig.OpenAsync());
        await rig.Harness.Context.DisposeComponentsAsync();

        rig.Visitor.SignOut();

        (await kafka.IsAuthorizedAsync(KafkaHarness.Primary, null, null, Token)).Should().BeFalse();
        AssertNothingOfTheStudioIsThere(await rig.OpenAsync());
        rig.Page.Bodies.Should().Be(1);
    }

    [Fact]
    public async Task A_page_stays_as_it_is_when_the_same_policy_admits_the_next_visitor_at_once()
    {
        await using Rig rig = await StartStatedByAsync("option");
        rig.Visitor.SignIn("ada", Admitted);
        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync();
        AssertThePageIsThere(routes);

        rig.Visitor.SignIn("ada", Admitted);
        await routes.InvokeAsync(static () => { });

        AssertThePageIsThere(routes);
        rig.Page.Bodies.Should().Be(1, "a circuit that reconnects names its visitor anew, and what they were doing stays");
    }

    [Fact]
    public async Task While_the_policy_is_asked_nothing_is_rendered_and_a_page_that_was_there_is_gone()
    {
        HeldRequirement held = new();
        await using Rig rig = await Rig.StartAsync(host => host.MapDataStudio().RequireAuthorization(policy => policy.AddRequirements(held)));
        rig.Visitor.SignIn("ada");

        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync();

        routes.RenderCount.Should().Be(0, "the prerendered page stays on screen until the answer");
        rig.Page.Bodies.Should().Be(0);
        held.Questions.Should().ContainSingle().Which.Answer.SetResult(true);
        AssertThePageIsThere(routes);

        rig.Visitor.SignIn("bob");

        await held.AskedAsync(2);
        await routes.InvokeAsync(static () => { }); // the page goes in the dispatcher's step that asked
        rig.Page.Disposed.Should().Be(1, "nobody has said yes to this visitor yet");
        routes.FindAll("h1, .ms-sidebar").Should().BeEmpty();
        held.Questions[1].Answer.SetResult(false);
        AssertNothingOfTheStudioIsThere(routes);
        rig.Page.Bodies.Should().Be(1);
    }

    /// <summary>One question at a time: a handler's scoped services may allow no more, and the next visitor waits for the answer about the one before.</summary>
    [Fact]
    public async Task An_answer_about_an_earlier_visitor_is_dropped()
    {
        HeldRequirement held = new();
        await using Rig rig = await Rig.StartAsync(host => host.MapDataStudio().RequireAuthorization(policy => policy.AddRequirements(held)));
        rig.Visitor.SignIn("ada");
        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync();

        rig.Visitor.SignOut();

        await routes.InvokeAsync(static () => { });
        held.Questions.Should().ContainSingle("the first question is still open");
        held.Questions[0].Answer.SetResult(true);
        await held.AskedAsync(2);
        rig.Page.Bodies.Should().Be(0, "the yes was about ada");
        held.Questions[1].Answer.SetResult(false);
        AssertNothingOfTheStudioIsThere(routes);
        rig.Page.Bodies.Should().Be(0);
        held.Questions.Select(static x => x.Visitor).Should().Equal("ada", null);
    }

    [Fact]
    public async Task A_link_followed_while_the_policy_is_asked_waits_for_the_same_answer()
    {
        HeldRequirement held = new();
        await using Rig rig = await Rig.StartAsync(host => host.MapDataStudio().RequireAuthorization(policy => policy.AddRequirements(held)));
        rig.Visitor.SignIn("ada");
        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync();

        rig.Harness.Navigation.Simulate(KafkaPage, intercepted: false);
        await routes.InvokeAsync(static () => { });
        held.Questions.Single().Answer.SetResult(true);

        AssertThePageIsThere(routes, "Kafka topics");
        held.Questions.Should().ContainSingle();
        rig.Page.Bodies.Should().Be(0, "the visitor had left for another page before the first was there");
    }

    /// <summary>The page goes with the render that follows the answer. What the page's services would do does not wait for that.</summary>
    [Fact]
    public async Task The_services_refuse_a_visitor_who_is_not_admitted_any_more()
    {
        await using Rig rig = await StartStatedByAsync("option");
        KafkaAuthorization kafka = rig.Harness.Context.Services.GetRequiredService<KafkaAuthorization>();
        StudioActivity activity = rig.Harness.Context.Services.GetRequiredService<StudioActivity>();
        activity.Record(new StudioAuditScope(KafkaText.Key, ["Primary"], "Primary", new KafkaAuditScope("primary", null, [])), "Look", "primary", StudioActionOutcome.Succeeded);
        rig.Visitor.SignIn("ada", Admitted);
        AssertThePageIsThere(await rig.OpenAsync());
        (await kafka.IsAuthorizedAsync(KafkaHarness.Primary, null, null, Token)).Should().BeTrue("the module has no policy of its own");
        (await activity.GetVisibleAsync(cancellationToken: Token)).Should().ContainSingle();

        rig.Visitor.SignOut();

        (await kafka.IsAuthorizedAsync(KafkaHarness.Primary, null, null, Token)).Should().BeFalse();
        (await kafka.IsAuthorizedAsync(KafkaHarness.Primary, "orders", KafkaCapability.SearchRecords, Token)).Should().BeFalse();
        (await kafka.AreAllAuthorizedAsync(KafkaHarness.Primary, ["orders"], null, Token)).Should().BeFalse();
        (await kafka.FilterClustersAsync([KafkaHarness.Primary], cancellationToken: Token)).Should().BeEmpty();
        (await kafka.FilterTopicsAsync(KafkaHarness.Primary, ["orders"], cancellationToken: Token)).Should().BeEmpty();
        (await activity.GetVisibleAsync(cancellationToken: Token)).Should().BeEmpty();

        rig.Visitor.SignIn("ada", Admitted);

        (await kafka.IsAuthorizedAsync(KafkaHarness.Primary, null, null, Token)).Should().BeTrue();
    }

    [Fact]
    public async Task A_service_that_is_called_while_the_policy_is_asked_waits_for_the_answer()
    {
        HeldRequirement held = new();
        await using Rig rig = await Rig.StartAsync(host => host.MapDataStudio().RequireAuthorization(policy => policy.AddRequirements(held)));
        KafkaAuthorization kafka = rig.Harness.Context.Services.GetRequiredService<KafkaAuthorization>();
        rig.Visitor.SignIn("ada");
        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync();
        held.Questions.Single().Answer.SetResult(true);
        AssertThePageIsThere(routes);
        rig.Visitor.SignIn("bob");
        await held.AskedAsync(2);

        Task<bool> call = kafka.IsAuthorizedAsync(KafkaHarness.Primary, null, null, Token).AsTask();

        call.IsCompleted.Should().BeFalse("nobody has said yes to this visitor yet");
        held.Questions[1].Answer.SetResult(true);
        (await call.Bounded()).Should().BeTrue();
        held.Questions.Should().HaveCount(2, "one policy is one question for each visitor");
    }

    /// <summary>Where nothing opened the studio: a circuit is held to the policy all the same, and a scope that is no circuit has nobody to ask about.</summary>
    [Fact]
    public async Task A_circuit_that_never_opened_the_studio_has_nothing_of_its_services_without_the_policy()
    {
        await using Rig rig = await StartStatedByAsync("option");
        KafkaAuthorization kafka = rig.Harness.Context.Services.GetRequiredService<KafkaAuthorization>();
        (await kafka.IsAuthorizedAsync(KafkaHarness.Primary, null, null, Token)).Should().BeTrue();

        await rig.Harness.Context.Services.GetRequiredService<StudioConnection>().OnConnectionUpAsync(null!, Token);

        (await kafka.IsAuthorizedAsync(KafkaHarness.Primary, null, null, Token)).Should().BeFalse();
        rig.Visitor.SignIn("ada", Admitted);
        (await kafka.IsAuthorizedAsync(KafkaHarness.Primary, null, null, Token)).Should().BeTrue();
    }

    [Fact]
    public async Task One_policy_is_one_question_whatever_page_the_visitor_goes_to()
    {
        HeldRequirement held = new();
        await using Rig rig = await Rig.StartAsync(host => host.MapDataStudio().RequireAuthorization(policy => policy.AddRequirements(held)));
        rig.Visitor.SignIn("ada");
        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync();
        held.Questions.Single().Answer.SetResult(true);
        AssertThePageIsThere(routes);

        rig.Harness.Navigation.Simulate(KafkaPage, intercepted: true);

        AssertThePageIsThere(routes, "Kafka topics");
        held.Questions.Should().ContainSingle();
    }

    [Fact]
    public async Task A_policy_the_host_adds_to_one_page_is_asked_on_the_way_to_it()
    {
        await using Rig rig = await Rig.StartAsync(
            static host => host.MapDataStudio().RequireAuthorization(Policy).Add(static endpoint =>
            {
                if (endpoint.Metadata.OfType<ComponentTypeMetadata>().Any(static x => x.Type == typeof(KafkaHome)))
                {
                    endpoint.Metadata.Add(new AuthorizeAttribute("operators"));
                }
            }),
            static options => options.AddPolicy("operators", static policy => policy.RequireClaim("role", "operator")));
        rig.Visitor.SignIn("ada", Admitted);
        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync();
        AssertThePageIsThere(routes);

        rig.Harness.Navigation.Simulate(KafkaPage, intercepted: true);

        AssertNothingOfTheStudioIsThere(routes);
        rig.Visitor.SignIn("ada", Admitted, ("role", "operator"));
        AssertThePageIsThere(routes, "Kafka topics");
    }

    [Fact]
    public async Task A_link_of_a_visitor_who_is_not_admitted_any_more_is_a_request()
    {
        await using Rig rig = await StartStatedByAsync("option");
        rig.Visitor.SignIn("ada", Admitted);
        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync(Page + "?q=1#part");
        AssertThePageIsThere(routes);
        rig.Visitor.SignOut();
        AssertNothingOfTheStudioIsThere(routes);

        string link = routes.Find("a").GetAttribute("href")!;
        link.Should().Be(Page + "?q=1", "a link to a fragment of the address on screen only scrolls");
        rig.Harness.Navigation.ForceLoads.Should().BeEmpty();
        rig.Harness.Navigation.Simulate(link, intercepted: true);

        rig.Harness.Navigation.ForceLoads.Should().ContainSingle("the server answers it, with the application's own sign-in").Which.Uri.Should().Be(link);
    }

    [Fact]
    public async Task A_policy_that_cannot_answer_has_admitted_nobody_and_the_fault_is_in_the_log()
    {
        await using Rig rig = await Rig.StartAsync(static host => host.MapDataStudio().RequireAuthorization(static policy => policy.RequireAssertion(static bool (_) => throw new InvalidOperationException("secret"))));
        rig.Visitor.SignIn("ada", Admitted);

        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync();

        AssertNothingOfTheStudioIsThere(routes);
        routes.Markup.Should().NotContain("secret");
        CapturedLogEntry entry = rig.Log.Entries.Should().ContainSingle().Subject;
        entry.EventId.Id.Should().Be(9233);
        entry.Level.Should().Be(LogLevel.Warning);
    }

    [Fact]
    public async Task A_policy_that_could_not_answer_is_asked_again()
    {
        bool works = false;
        await using Rig rig = await Rig.StartAsync(host => host.MapDataStudio().RequireAuthorization(policy => policy.RequireAssertion(_ => works ? true : throw new InvalidOperationException("away"))));
        rig.Visitor.SignIn("ada", Admitted);
        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync();
        AssertNothingOfTheStudioIsThere(routes);
        works = true;

        rig.Harness.Navigation.Simulate(Page + "?again", intercepted: false);

        AssertThePageIsThere(routes);
    }

    [Fact]
    public async Task The_scroll_to_a_fragment_waits_for_the_page_that_has_it()
    {
        HeldRequirement held = new();
        await using Rig rig = await Rig.StartAsync(host => host.MapDataStudio().RequireAuthorization(Policy).Add(endpoint =>
        {
            if (endpoint.Metadata.OfType<ComponentTypeMetadata>().Any(static x => x.Type == typeof(KafkaHome)))
            {
                endpoint.Metadata.Add(new AuthorizationPolicyBuilder().AddRequirements(held).Build());
            }
        }));
        rig.Visitor.SignIn("ada", Admitted);
        IRenderedComponent<StudioRoutes> routes = await rig.OpenAsync();
        AssertThePageIsThere(routes);

        rig.Harness.Navigation.Simulate(KafkaPage + "#topics", intercepted: true);

        await held.AskedAsync(1);
        rig.ScrolledTo.Should().BeEmpty("there is nothing to scroll to yet");
        held.Questions[0].Answer.SetResult(true);
        AssertThePageIsThere(routes, "Kafka topics");
        routes.WaitForAssertion(() => rig.ScrolledTo.Should().Equal(KafkaPage + "#topics"));
    }

    /// <summary>The visitor whose request the policy admits by something only the request has: the request is answered, and what it is answered with is the refusal, as the circuit's is.</summary>
    [Fact]
    public async Task A_policy_that_needs_the_request_admits_nobody_to_the_studio()
    {
        await using Rig rig = await Rig.StartAsync(static host => host.MapDataStudio().RequireAuthorization(static policy => policy.RequireAssertion(static context => context.Resource is HttpContext)));
        rig.Visitor.SignIn("ada", Admitted);

        AssertNothingOfTheStudioIsThere(await rig.OpenAsync());

        using HttpClient client = rig.Host.GetTestClient();
        using HttpResponseMessage response = await client.GetAsync(new Uri(Page), Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        string html = await response.Content.ReadAsStringAsync(Token);
        html.Should().Contain("Not authorized").And.NotContain("Host page");
    }

    [Fact]
    public async Task The_document_is_drawn_for_a_visitor_the_middleware_and_the_policy_both_admit()
    {
        await using Rig rig = await Rig.StartAsync(static host => host.MapDataStudio().RequireAuthorization());

        using HttpClient client = rig.Host.GetTestClient();
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri(Page));
        request.Headers.Add(TestAuthenticationHandler.UserHeader, "ada");
        using HttpResponseMessage response = await client.SendAsync(request, Token);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        string html = await response.Content.ReadAsStringAsync(Token);
        html.Should().Contain("Host page").And.NotContain("Not authorized");
    }
}

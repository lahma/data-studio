# Authorization and capabilities

This is the full text of D4 and D5 (see also D27's *Reach, not scope* in sql-and-catalog.md, and D35 in kafka.md for the Kafka module's own policies). AGENTS.md states each rule in brief; this document holds the detail and wins where they differ.

## D4

**D4 — Capabilities are a class of booleans, all defaulting to `false`.** A freshly mapped studio is a
read-only browser; `marten.Capabilities = MartenCapabilities.All()` is the one-line, greppable opt-in, and
a disabled control names the exact property a host would have to set. A page reached by its address for a feature that is off says
only that it is not available here (the Kafka module's pages since #74, the SQL console since #88); the capability chip names the
property there. This is Hangfire's
GHSA-7rq6-7gv8-c37h applied to the write axis: the dashboard that is dangerous by default is the one
someone maps without reading the docs. Each module has its own class: `MartenCapabilities`, `PostgresCapabilities` and
`KafkaCapabilities`. `PostgresCapabilities` has four, all reads authorized like writes
(`BrowseDatabase`, `ViewDefinitions`, `ViewDatabaseActivity`, `RunSql`), on the same terms; `KafkaCapabilities` has four too
(`SearchRecords`, `ReadPayloads`, `ExportRecords`, `LiveTail`).

## D5

**D5 — Three authorization layers, plus two process-wide switches.** The shell's `AuthorizationPolicy`
(`DataStudioOptions`) decides who gets in, on every endpoint including the front page; the module's store policy
(`MartenOptions.StoreAuthorizationPolicy`) decides which store, database and tenant, resource-based and enforced
on **every** data call rather than only at the selector; `WriteAuthorizationPolicy` decides each mutating
call, against the same resource with the capability name attached. Two switches and the capabilities sit on top
of all three: the shell's `ReadOnly` turns every module's capabilities off, and a module's own (`MartenOptions.ReadOnly`,
`PostgresOptions.ReadOnly`) turns off that module's only - the Kafka module has none of its own and obeys the shell's. A startup guard
refuses a mapping that answered none of it, because "I forgot to add
`RequireAuthorization`" must not be a silent state. The Postgres module has the same layers with
`PostgresOptions.SourceAuthorizationPolicy` asked about a `PostgresResource` in place of the store policy (D30), and the
Kafka module has `ClusterAuthorizationPolicy` and `CapabilityAuthorizationPolicy` on a `KafkaTopicResource` (D35). A module's options have no
`AuthorizationPolicy` of their own.

**The policy that opens the studio is asked in the circuit too.** `UseAuthorization` asks it on a request, and a circuit outlives
its requests. `StudioRoutes`, the one interactive component that draws anything of the studio, asks `IStudioAdmission` before its
first render, on each move to another page, and when `AuthenticationStateProvider` reports a change, which the framework also
raises at every reconnect. Until the answer is yes no layout, module host or page is *created*: hiding a page's markup would leave
its code running. `StudioAdmission` reads what was stated off the finished endpoints, the studio's circuit endpoints and the
page's own, and both have to admit the visitor, so it does not matter whether the host used the option, `RequireAuthorization()`
on the mapping or on a group, or the `FallbackPolicy`; `AllowAnonymous()` wins, as in the middleware. **Where nothing is stated,
nobody is admitted**: the startup guard refuses such a mapping, and one made too late for it is held to the same rule. The visitor
is the circuit's and there is no request: a handler gets no resource, and the policy's schemes are not run. Measured in a browser:
a policy that needs `context.Resource` to be the `HttpContext` admits nobody; one with a scheme that is not the default admits its
visitor in the circuit that the studio opened, whose request the middleware authenticated with that scheme, and not in one that
the host's own app opened before an enhanced navigation. Answers are kept until the visitor changes, by what was stated, so a
studio with one policy asks it once for each visitor. One question is open at a time, because a handler may use a scoped service
that allows one operation at a time (a `DbContext`): whoever asks meanwhile waits and then finds the answer. While a policy that
waits is asked, a page that was there is removed, so a reconnect creates it again; one that answers at once removes nothing. A
policy that throws has admitted nobody and is event 9233 (`OpeningPolicyFailed`); that is no answer, so it is not kept.

**The services are held to it too** (hard rule 5). A page goes with the render that follows the answer, and a refusal belongs in
front of the operation, not in what is drawn. `StudioAuthorization` (the database modules), `KafkaAuthorization` and
`StudioActivity.GetVisibleAsync` ask `IStudioAdmission.StillAdmitsAsync` first, whether or not the module has a policy of its own:
the answer `StudioRoutes` got, or, once the visitor changed, the answer about who it is now. `StudioAdmission` listens to the
provider itself, because it lives as long as the circuit and the router may not. A copy or a file that a page hands over beside
the screen goes through `StudioHandOver`, which asks the same (`HandOverConventionTests`). Outside a circuit, where nothing opened
the studio, the answer is yes: there is no visitor. A module's service that reads or acts for a visitor goes through its
authorization service, and a new module's asks the same question first. `StudioAuthorizationAdmissionTests` holds it for the
modules, `OpeningPolicyInTheCircuitTests` in a circuit, over a really mapped studio.

The policy is a page's only gate where a module has none of its own configured, so nothing else of the studio may be drawn above
`StudioRoutes`.

Known limit: under a policy refusing by registered name, a case variant tells a refused source or database from a missing
one, as matching ignores case.

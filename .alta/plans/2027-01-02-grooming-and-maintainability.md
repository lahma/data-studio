---
title: Grooming: test support, convention tests, the stylesheet, samples, the build tool and a short list in src
status: in-progress
created: 2027-01-02
summary: A duplication and dead-code survey of the whole solution (Passenger's clone finder and analyzers, plus a line-window scan of Razor, CSS and tests). The product code is clean (under 1 % repeated C#, 2 % repeated Razor); the maintenance cost sits in the test support that every suite links out of the Marten test project, in convention tests written once per suite, in 8,500 lines of tests that pin a 20,000-line stylesheet section by section, and in the seven samples. Fallout moves to 10.5.2 and the dependencies that do not ship are refreshed, with every shipped floor kept. Ten phases, smallest and safest first, each one keeping behaviour and proven by the baselines that already exist.
---

# Grooming: test support, convention tests, the stylesheet, samples, the build tool and a short list in src

## What was measured, and how

Read on 2027-01-02 at `cbf83cd1`, in the worktree `alta/faithful-zambezi-cs8v`.

- **Passenger `clones`** over the solution (3,673 C# files): 121 clone groups at 150 tokens; over `src/` alone, 102 groups at 90 tokens.
- **Passenger `diagnostics` by rule**, solution-wide: `IDE0051`, `IDE0052`, `IDE0060` (unused members, fields, parameters), `CA1812`, `CA1869`, `SYSLIB1045`.
- **A line-window scan** for what the clone finder does not read (Razor, CSS) and for whole-file overlap: runs of 8 to 12 identical significant lines shared by two files.
- **Counts from git**: lines and tests per project, linked `<Compile>` items, files with the same name in several projects.
- **nuget.org**, for every row of `Directory.Packages.props` and for Fallout; and **a probe of Fallout 10.5.2** in a throwaway copy of `HEAD` (`.\build.ps1 TestPlan`, then the generated files compared with the committed ones).

| Area | Size | Repeated |
|---|---|---|
| `src/` C# | 1,436 files, about 400,000 lines | 0.8 % of significant lines |
| `src/` Razor | 331 files | 2.1 % |
| `tests/` C# | 2,096 files, about 490,000 lines, about 16,700 tests | 0.8 % |
| `samples/` | 124 files | 8.9 % |
| `studio.css` | 20,001 lines, 573 KB | 330 selectors declared more than once; 35 % of its bytes are comments |

**The product code is in good shape.** The fences and the two kits have done their work: there is no large copied block in `src/`. The plan therefore spends little there. What costs maintenance is structural: the same thing written once per suite, per sample or per work packet.

Not measured: run time. No suite was run and nothing was profiled. Phase 0 takes the numbers before anything claims to be faster.

## Findings

| # | Finding | Evidence |
|---|---|---|
| F1 | The Marten test project is the shared test library of every suite. | 30 distinct files linked out of `tests/DataStudio.Marten.Tests/` by 102 `<Compile Include="../…">` lines in 13 projects; with the files linked out of the Postgres, Kafka and Wolverine suites, 44 files and 119 lines (29 in the Postgres suite, 19 in the Kafka one). `tests/Shared/` holds only `Browser/`, though `tests/AGENTS.md` says a helper two suites need goes there. |
| F2 | Byte-identical and near-identical support files. | Identical: `MartenSettingsOf.cs`, `MartenHealthEvaluationAt.cs`, `StoreRoutesForTests.cs`, `NpgsqlKeywords.cs`, `PostgresHealthEvaluationAt.cs`. Near: `DockerAvailability.cs` ×5 (8 differing lines between three of them), `TestBounds.cs` ×3, `PostgresFact.cs` ×2, `PostgresFixture.cs` ×2, `HealthSweepProbe.cs` ×2 (68 differing lines of 194), `HealthLiveTestAttributes.cs` ×2, `HealthLiveTestConventionTests.cs` ×2, `BrowserSuiteFixture.cs` ×6. |
| F3 | 61 private `AuthenticationStateProvider` classes in tests, 48 of them in the live Marten suite. | `SignedInProvider`, `Anonymous`, `SignedIn`, `AnonymousAuthenticationStateProvider`: the same six lines (`PgVectorLiveTests.cs:463`, `SchemaNoDdlLiveTests.cs:286`, …), beside a shared `TestAuthenticationStateProvider` that nine projects already link. The same 47 files each build their own `ServiceCollection`. |
| F4 | Convention tests written once per suite. | `*NoAsyncVoidTests` ×6 (four are 25 of 32 lines alike); the version guards' IL scan `ForbiddenMembersIn` ×5 (40 lines, exact); `CalledMethods` in `ForbiddenConfluentCallsTests` and `ForbiddenDekafCallsTests` (55 lines, exact); `PublicApiTest` ×9; `*PackReadinessTests` ×3; `*TestsClearNoSharedPoolTests` ×2; `StorageEnsuringCallTests` ×2; `RowSqlBaselineTests` ×3. `ModuleVersionGuardContract` and the Kafka `WireContract` already show the shape that avoids this. |
| F5 | Browser walks copied per sample. | The overview's two anatomy facts in four suites (99 % alike: `OverviewAnatomyScenarioTests`, `ModulePagesBrowserTests`, `FisherOverviewBrowserTests`, `PageAnatomyScenarioTests`); `NavigationScenarioTests` and `HeaderScenarioTests` in the Marten and Postgres live suites (45-line facts 98 % alike). |
| F6 | The stylesheet is ordered by work packet, and so are its tests. | D26 appends a titled section per packet (`UX3-KIT` … `UX3-POLISH-2`, `UX3-FINAL`, `1.2-FINAL-FIX-4`). 71 test files, 8,510 lines, read it as text; 25 `StylesheetTests.Ux3*.cs` partials (of the class's 40) repeat the same three facts (appended once after section X; every selector prefixed and no literal colour; rooted at a class declared nowhere earlier). |
| F7 | Tests that assert something removed stays removed, and tests named for a packet. | Seven `The_dead_…_rules_are_gone` facts list class names that no longer exist anywhere. 37 files (5,484 lines) are named `Ux3Polish`, `UxFixB`, `FinalPolish`, `FisherFinal`…: a reader cannot find the tests of a page by the page's name. |
| F8 | Samples repeat their scaffolding. | `LoginEndpoints.cs` ×7 (53 of 70 lines identical), `DevUsers.cs` ×7, `SamplePolicies.cs` ×7, `EphemeralPostgres.cs` ×5, and the demo domain twice (`Sample.Fisher/Domain` and `Sample.Marten.Domain`: `OrderSummary.cs` 26 of 26 lines). |
| F9 | A short list of real clones in `src/`. | See phase 6. The largest: four version guards, `KafkaLogValue`, eight Fisher-and-Marten pairs, seven `Failure`/`Unreachable` builders in the Postgres packages. |
| F10 | Dead code the compiler does not report. | Fields assigned and never read: `DekafScanReader.cluster` and `.loggers`, `DatabaseReachAuthorization.logger`, `CapacityReader.settings`, `VisitorSnapshotBuilder.settings`, `StatementFindContributor.settings`. Unused parameters: `FirebirdTokenizer.cs:217`, `FisherTenantOverviewService.cs:548`, `KafkaText.cs:372`, `DaemonCheckFacts.cs:473`, `TenantOverviewService.cs:619`, `ConnectionHints.cs:282`, `HotUpdateCheck.cs:232`, `HealthExportSummary.cs:282` and `:292`, `PostgresDatabases.cs:56`. Unused private members: `RuntimeFeature` constructor, and 10 in tests (`Token`, `Ct`, `CheckAsync`, `PlanOf`, `ConfirmButton`, `NearBudget`). |
| F11 | Area guidance that is not brief. | `build/AGENTS.md` is 36 KB and `src/DataStudio.Kafka/AGENTS.md` 25 KB (D36 and D37 are each a page), against the root file's own rule that an area file states a decision in brief and `docs/maintainers/` holds the full text. Both load into every session that opens a file of their area. |
| F12 | Fallout is one stable release behind, and carries a pin that release removes. | `.config/dotnet-tools.json` and `build/_build.csproj` say 10.5.1; stable is 10.5.2 (2026-12-29), which asks for YamlDotNet 18.1.2 itself, so the pin in `build/_build.csproj` and its budget row go, as their own comment says. Probed: 10.5.2 without the pin compiles, `TestPlan` succeeds, and the four workflows and `.fallout/build.schema.json` regenerate with the committed content. 11.0.x stays out: it is the edge channel (`build-and-release.md`, *Build*). |
| F13 | On Windows every local build run leaves the five generated files modified, and warns that all four workflows changed. | Fallout writes them with CRLF; the tree has them with LF (`*.yml text eol=lf`). The content is the same (equal hashes with the CR removed, at 10.5.1 and at 10.5.2), but `git status` lists five files and the run prints "Configuration files for GitHubActions (…) have changed" four times, every time. The warning that should tell of a stale workflow is always on, and an IDE that runs the build project when it opens the solution dirties the tree by itself (this worktree, 14:49). |
| F14 | Dependencies that do not ship are behind. | Testcontainers 4.15.0 (4.17.0 is out, and 4.16.0 removes the need for the loopback listener in `KafkaFixture.cs:138`, as `testing.md` already says), `Microsoft.NET.Test.Sdk` 18.10.0 (18.13.0), bunit 2.13.3 (2.16.3), `Microsoft.Playwright` 1.62.0 (1.66.1), `Microsoft.AspNetCore.TestHost` and `.Mvc.Testing` 10.0.12 (10.0.16). Latest-tested versions: Marten 10.0.0 (10.7.0 is out), Wolverine 7.2.0 (7.4.4), Dekaf 1.35.0 (1.36.1). |

Checked and **not** a problem: `PlanKeyCatalog.Build` (30 clone groups, but it is a table written as statements: data, not logic); `SYSLIB1045` and `CA1869` report nothing in `src/`; `CA1812` reports only types the container creates.

## Guardrails for every phase

- **Each step keeps behaviour, and the existing baselines are the proof**: `WordsTests` (D49), `PublicApiTest` (rule 7), `RowSqlBaselineTests`, `ShellGoldenTests`. A step that moves one of them stops and says why before accepting it.
- **The fences decide how code is shared** (rule 16). Where two packages may not reference a common one, the shared code is a linked source file in `src/Shared/`, as `ModuleVersionGuard.cs` is. Nothing here adds a project reference, a package (rule 1) or a public member.
- **No test is deleted because it is old.** A test goes when another test fails for the same reason, or when what it guards no longer exists. Each deletion names the test that still covers the behaviour.
- **One phase, one pull request**; phases 2, 3 and 6 split further by suite or by package. Run the fast suite of each project touched, once.
- **Routing (D21)**: moves and renames with a table are `studio-grunt` packets; phases 3, 5 and 6 are `studio-implementer` packets whose design this plan and the packet state; `studio-reviewer` reads every packet that touches `src/`.
- A new directory gets its line in `docs/maintainers/layout.md` in the same pull request (`AgentsLayoutTests`).

## Phase 0: the numbers before

- [ ] Record, per test project: test count, wall time of `dotnet test`, and the 20 slowest tests (`--logger trx`). Keep the table in this plan.
- [ ] Record the build time of `.\build.ps1 Compile` from clean.
- [ ] Record `studio.css` as served by the Marten sample: raw, gzip and Brotli bytes.

These are what phases 2 to 5 are judged by. A phase that makes a suite slower says so.

## Phase 1: dead code (F10)

- [x] Remove the six unread fields and their constructor parameters where nothing else takes them (`CapacityReader` still needs its settings in the constructor).
- [x] Remove the unused parameters in `src/`: nine of the ten. `PostgresDatabases.CreateConnection(usage)` keeps its own: it is `IStudioDatabase`'s member with the provider's type, and the callers say what they open the connection for.
- [x] Remove the unused private members in tests and in `build/`. Left: `WolverineBrowserTests.NearBudget`, a file another branch is changing. `RuntimeFeature`'s private constructor is not dead: its table is empty by decision, and `MartenRuntimeProbeTests` holds the mechanism.
- [x] `IDE0052` is an error in `src/` (`.editorconfig`). `IDE0051` is not: all six of its findings there are false (five records' `PrintMembers` and that constructor). `IDE0060` is not either, for Marten's projection methods.

## Phase 2: one shared test support (F1, F2, F3)

The aim: `tests/Shared/` is where shared test source lives, and no test project links a file out of another test project.

- [ ] Create `tests/Shared/Support/` and `tests/Shared/Conventions/`. Move the 30 files linked out of `DataStudio.Marten.Tests` (`RepositoryRoot`, `Baseline`, `WordsSnapshot`, `SourceScanner`, `LogEventScan`, `SuiteCultureTests`, `BunitConventionTests`, `ModuleVersionGuardContract`, `TestAuthenticationStateProvider`, `CapturingLoggerProvider`, `EveryoneIsAdmitted`, `ShellGolden`, the `Fake*` services…), and the ones linked out of the Postgres, Kafka and Wolverine suites (`ManualTimeProvider`, `RecordingNavigationManager`, `PlanParity`, `TestLogEscape`, `CountingCodec`, the four `WolverineShellContext` files).
- [ ] Replace the 119 `<Compile Include>` lines by named groups in `tests/Directory.Build.targets`, chosen per project by a property (`DataStudioTestSupport="Core;Bunit;TestServer;Database"`), so a project file says which groups it takes and not which files. Namespaces do not change in this step.
- [ ] Replace the five identical copies and the near-identical ones of F2 by one file each. `DockerAvailability`, `PostgresFact`, `PostgresFixture` and `HealthSweepProbe` differ by a label or a container name: that becomes the suite's `ThisSuite` data, as the browser harness already does it.
- [ ] Give the live suites one set of visitors (`TestVisitors.SignedIn(name)`, `.Anonymous`) in `tests/Shared/Support/`, and replace the 61 private providers. Then extract the host the 47 live Marten classes build by hand into one builder that takes the differences (store options, capabilities, visitor) as arguments. Do this class by class within one folder per pull request (`Schema/`, `Projections/`, `Health/`…), since each is a live class to run.
- [ ] Update `tests/AGENTS.md` ("One browser harness" becomes one shared folder with its groups), `docs/maintainers/testing.md` and `layout.md`.

Risk: `BunitConventionTests` and `SuiteCultureTests` assert that each project compiles them; the group mechanism must keep that visible to those tests.

## Phase 3: each convention written once (F4)

The shape is the one `ModuleVersionGuardContract` and `WireContract` have: an abstract class in `tests/Shared/Conventions/` that holds the facts, and a subclass per suite that holds only the suite's data (its assembly, its allow-list).

- [ ] `NoAsyncVoidContract`: the IL scan and its anti-vacuity theory once; six subclasses of three lines.
- [ ] `IlCalls` helper: `ForbiddenMembersIn` (five copies) and `CalledMethods` (two) become one IL reader. The five version guard test classes keep their own facts and lose 40 lines each.
- [ ] `PublicApiContract` for the nine `PublicApiTest` classes, `PackReadinessContract` for the three database modules (and the others that check the same metadata), `NoSharedPoolClearContract` for SQLite and Fisher, `StorageEnsuringCallContract` for Marten and Fisher.
- [ ] `RowSqlBaselineContract`: the three `RowSqlBaselineTests` keep their dialect, their tables and their baseline file, and share the skeleton that walks the statements.

Acceptance: the same test names run as before in each suite (compare `dotnet test --list-tests` before and after), and no `.verified.txt` moves.

## Phase 4: browser walks that are the same page (F5)

- [ ] Move the overview's two anatomy facts, the navigation facts and the header facts into shared scenario classes in `tests/Shared/Browser/Scenarios/`, driven by what `SampleSiteBase` already says about a sample (its overview address, its longest fact, its rail). Each suite keeps a subclass and its own walks.
- [ ] Split `PageAnatomyScenarioTests.cs` (3,528 lines, one class) by page, in partial files named for the page.

## Phase 5: the stylesheet and its tests (F6, F7)

Two parts. The first changes no CSS and needs no decision. The second reverses part of D26 and is the owner's call.

**5a. Tests, within D26 as it stands.**

- [ ] One data-driven `StylesheetSectionTests`: a table of sections in file order, and the three facts every `Ux3*` partial repeats, run for each row. The partials keep only what is theirs (a measured value, a contrast ratio). Expected: 25 files shrink to their own facts, and a new section adds one row.
- [ ] Replace the seven `…_rules_are_gone` facts by one convention that is stronger: every `.ms-` class the stylesheet declares is used by some `.razor`, `.cs` or `.js` file of `src/`, with a reasoned allow-list. It catches the next dead rule, which a list of old names cannot.
- [ ] Rename the 37 packet-named test files to what they test (`Ux3PolishBrowserTests` into the pages it walks, `ConnectionUxFixATests` into `ConnectionPageTests`' partials). Pure moves: a `studio-grunt` packet with the table of renames.

**5b. The stylesheet itself: decide, then plan separately.**

The file grows by appending, so a page's rules are in up to five places and 330 selectors are declared more than once; D26 says why (a later section wins on purpose, and each packet's report stays checkable). The alternative is one section per component or page, each selector declared once, with `@layer` holding the order the cascade now holds by position.

- [ ] Decide: keep D26's order, or fold the sections by page at the next major version. Recommended: fold, as a plan of its own, after 5a, because the fold is only safe once the tests stop naming sections by position, and the browser suites (`TableFit`, the anatomy walks) are its regression net.
- [ ] Independently: measure what stripping comments at pack saves after Brotli (phase 0's numbers). 201 KB of 573 KB are comments. If the saving is real, strip in the Fallout `Pack` target with code of the build's own (no package, rule 1) and keep the source file as it is.

## Phase 6: the clones in src (F9)

Each row is one packet. "Where" is the only place the fences allow.

| Clone | Copies | Where it goes |
|---|---|---|
| `KafkaConfluentVersionGuard`, `KafkaDekafVersionGuard`, `KafkaWolverineVersionGuard`, `WolverineVersionGuard.EnsureShell` | 4 × about 70 lines | Link `src/Shared/ModuleVersionGuard.cs`, which exists for this and which six packages already link. The refusals' sentences are each package's words (D49): give the shared guard the two sentences as arguments so no `WordsTests` baseline moves. |
| `KafkaLogValue` (a "verbatim port" held equal by `KafkaLogValueParityTests`) | 2 | Move `StudioLogValue`'s escaping core to `src/Shared/` and link it into the core and the Kafka engine, as the Wolverine module already links `StudioLogValue.cs`. The parity test then has nothing to compare and goes. `KafkaCoreFenceTests` scans the source text: the linked file must name no studio namespace. |
| Fisher and Marten: `StoreRegistry.TryResolve` (50 lines) and `DisplayNameFor`, `RunStepsAsync`, `SampleJsonKeys`, `ShapeRoundTrip.Check`, `TenantOverviewService.GetAsync`, `ProjectionDataService.GetSummaryAsync` and the daemon card, the write preview's `Where` | 8 pairs | The store kit (D53: "the logic that depends on no store"). Each moves as a static helper or a base class the two services call; `StoreKitFenceTests` must still find no store's name in it. |
| `Failure` in `AuroraFactsReader`, `ReplicationFactsReader`, `ServerSettingsFactsReader`; `Failure` in `SessionActivityService`, `StorageService`; `Unreachable` in `ReplicationService`, `ServerPageService` | 7 | One helper in the engine for the readers, one in the Postgres module for the services. Audit and log calls stay at the call site (rule 5). |
| `KafkaCorrelationService` and `KafkaSearchService`: `StartAsync`'s gate, `RecordScan`, `Bounds` | 3 pairs | One internal scan-start helper in the Kafka module. Authorization code: the orchestrator reviews it itself (D21). |
| `KafkaEngineOptionsValidation.ValidateContributed` and `.ValidateCluster` | 35 lines, exact | One private method in the same type. |
| `RowFilterGrammar.TryReadQuoted` and `SearchGrammar.TryReadQuoted` | 24 lines, exact | The database kit; the store kit references it. |
| `TargetParameters` in `HealthTableQueries`, `IndexLintQueries`; `TableParameters` in `ColumnValueRowsQueries` | 3 | One helper in the engine's `Internal/Sql/` (rule 4: it stays inside a builders' folder). |
| `DocumentWriteService`: `DeleteAsync`, `UndeleteAsync`, `BulkDeleteAsync`; `DeleteCoreAsync`, `UndeleteCoreAsync`; the same pair in `FisherDocumentWriteService` | 5 + 2 | One guarded-write skeleton per service: capability, scope, operation, audit, in that order and in one place. This is rule 5's path: live suite too. |
| `EventQueryBuilder`: `BuildStreams`, `BuildRecentlyActiveStreams`, `BuildStreamsByRecentActivity` | 19 lines × 3 | One private method; `RowSql`-style baselines prove the text is the same. |

Not planned: splitting the large services (`EventDataService` 2,675 lines, `TableRowService` 2,528, `DocumentDataService` 2,367, `DocumentWriteService` 2,338). They are long, not repetitive, and several are already partial classes. Split one only when a change in it is hard to review because of its length.

## Phase 7: the samples (F8)

- [ ] `samples/Shared/Auth/` with `LoginEndpoints.cs`, `DevUsers.cs` and the common part of `SamplePolicies.cs`, linked by the seven hosts. A sample stays a program a person can read top to bottom, so only what is identical moves; each host's own policies stay in the host.
- [ ] `samples/Shared/EphemeralPostgres.cs` for the five copies (D18's banner and refusal in one place).
- [ ] The demo domain: `Sample.Fisher/Domain` duplicates `Sample.Marten.Domain`. Link the event and document types that are the same. D17 holds: the domain references no studio either way.
- [ ] `ReadmeSnippetTests` reads `#region` bodies of each `Program.cs`: no region may move out of it.

## Phase 8: guidance (F11)

- [ ] `src/DataStudio.Kafka/AGENTS.md`: cut D36, D37 and D43 to the brief form the other decisions have (what, the one rule to keep, the link). Their full text is already in `docs/maintainers/kafka.md`; move there what is only in the area file.
- [ ] `build/AGENTS.md` (36 KB): the same, into `build-and-release.md` and `package-budget-changes.md`.
- [ ] Tests that read these files: `~Conventions` in the Marten suite.

## Phase 9: Fallout and the dependencies that do not ship (F12, F13, F14)

**Every floor of a shipped package stays where it is** (D3): Marten 10.0.0, Npgsql 9.0.4, `Microsoft.Data.Sqlite.Core` 8.0.0, FirebirdSql 10.3.4, JasperFx.Events 3.23.0, Fisher 2.0.0, Wolverine 7.0.0, Confluent.Kafka 2.14.0, Dekaf 1.34.0 and the `Microsoft.Extensions.*` floors. This phase moves only what builds and tests the packages, and the versions CI tests beside the floors.

- [x] **Fallout 10.5.2**: the local tool in `.config/dotnet-tools.json` and both `PackageReference`s in `build/_build.csproj`; remove the `YamlDotNet` pin and its comment. Update D15 and the two budget rows in `build/AGENTS.md`, `build-and-release.md` (the channel paragraph and the pin's), and add a dated entry to `package-budget-changes.md` (rule 1: a pin that goes is a budget change). Run `.\build.ps1 TestPlan` and `~Conventions` (`WorkflowGenerationTests`, the versions these files state). The regenerated workflows are expected to be the committed ones; if one moves, it is committed with the bump (rule 2).
- [x] **Generated files with LF on every machine**: fixed in Fallout already ([Fallout-build/Fallout#771](https://github.com/Fallout-build/Fallout/pull/771), merged 2026-12-16), which keeps the line breaks of the file that is there. It is on the edge channel only, and 10.5.2 was cut without it, so it arrives with the next stable release. No workaround of ours; `build-and-release.md` (*Build*) says what the noise is, how to put the files back, and when the paragraph goes.
- [x] **Test and build packages**, one pull request, each with its dated budget entry: Testcontainers 4.17.0 for the three `Testcontainers.*` rows, and with it drop `.WithListener("localhost:9095")` from `KafkaFixture` and the *loopback listener* paragraph of `testing.md`; `Microsoft.NET.Test.Sdk` 18.13.0; bunit 2.16.3; `Microsoft.AspNetCore.TestHost` and `.Mvc.Testing` 10.0.16 (10.0.x only: D1). Run every fast suite once and the Kafka live suite.
- [ ] **Playwright 1.66.1**, on its own: it changes the browser the `Browsers` target installs. Run the five browser suites and read the screenshots the README uses.
- [ ] **Latest-tested versions**, each a pull request of its own, as *Build* prescribes: Marten 10.7.0 (it moves off its floor, so `marten-latest.yml` gains the Marten jobs and is regenerated; `MartenApiSurfaceTest` and both suites at `--marten-version latest`), Wolverine 7.4.4 with its Marten, Dekaf 1.36.1 (`DekafCallbackClassificationTests` is the tripwire for a new setting). Fix or record every difference; a fix must hold at the floor too.
- [ ] **Proof that nothing shipped moved**: `.\build.ps1 Pack` before and after, and the dependency groups of the sixteen nuspecs are equal; no `PublicApi` baseline moves.

Held on purpose, and they stay: xunit.v3 3.2.2, `xunit.runner.visualstudio` 3.1.5 and `GitHubActionsTestLogger` 2.4.1 (xunit.v3 4 drops the VSTest mode Fallout's `ITest` drives; revisit when both speak Microsoft.Testing.Platform 2), Roslyn 5.0.0 (the compiler of the 10.0.100 SDK `global.json` allows), `Microsoft.AspNetCore.App.Internal.Assets` 10.0.0 (D22), and Fisher, which has a floor and no latest-tested property: adding one is a change of what CI runs, not of this plan.

## Order and size

| Phase | Risk | Size | Depends on |
|---|---|---|---|
| 0 Numbers | none | an hour | |
| 1 Dead code | low | one small pull request | |
| 2 Test support | low, wide | three to five pull requests | 0 |
| 3 Conventions once | low | one per convention | 2 |
| 4 Browser walks | medium (live runs) | two | 2 |
| 5a Stylesheet tests | low | two | 2 |
| 5b Stylesheet order | high | its own plan | 5a, a decision |
| 6 Clones in src | medium; the write path and the Kafka gate high | one per row | |
| 7 Samples | low | one | |
| 8 Guidance | none | one | |
| 9 Fallout and dependencies | low; the latest-tested bumps medium | one for Fallout, one for line endings, one for test packages, one for Playwright, one per latest-tested version | |

Phases 1, 6, 7, 8 and 9 do not depend on the others and can go first or in parallel worktrees. Phase 9's first two steps are the cheapest of the plan and remove a daily nuisance: start there.

## Decisions for the owner

1. **D26** (phase 5b): keep the append order, or fold the stylesheet by page behind `@layer` at the next major. Recommended: fold, planned separately.
2. **Phase 1**: *settled 2027-01-02:* `IDE0052` is an error in `src/`; `IDE0051` is not, because every finding it has there is false.
3. **Phase 2**: shared test source stays linked files with groups (recommended: no new project, no change to the fourteen-project glob of D16), or becomes a `tests/DataStudio.Testing` project. A project would put bUnit and `TestServer` into suites that must not have them, which the fences test.
4. **Phase 6, first row**: the Kafka guards' sentences stay byte for byte (recommended), or take the shared guard's wording and move four words baselines.
5. **Phase 9**: where the LF fix lives. *Settled 2027-01-02:* in Fallout, where it is merged already (#771); we take it with the next stable release.
6. **Phase 9**: whether the latest-tested bumps belong to this grooming or to the release they precede. Recommended: Fallout, the line endings and the test packages now; Marten 10.7.0, Wolverine 7.4.4 and Dekaf 1.36.1 each when there is time to read what fails.

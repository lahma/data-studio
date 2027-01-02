using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;

using DataStudio.Marten.Tests.Conventions;
using DataStudio.Wolverine.Internal;

using Microsoft.Extensions.DependencyInjection;

namespace DataStudio.Wolverine.Tests.Conventions;

/// <summary>
/// <c>AddWolverine</c>'s startup guard over the shell, held to the contract of every package that shares the check, and what only this module needs: it refuses a Wolverine below its floor or of
/// another major (D57), and neither the guard nor the public method calling it names a type of Wolverine or JasperFx, which is checked on the IL.
/// </summary>
public sealed class WolverineVersionGuardTests : ModuleVersionGuardContract<WolverineGuardedModule>
{
    private static readonly Assembly Module = typeof(WolverineModuleOptions).Assembly;

    /// <summary>The floor is the build's: 7.0.0 now, read from the assembly's metadata, and the same as <c>Directory.Packages.props</c> says.</summary>
    [Fact]
    public void The_floor_is_the_one_the_build_wrote_and_Directory_Packages_props_says()
    {
        string props = File.ReadAllText(RepositoryRoot.Combine("Directory.Packages.props"));
        string declared = Regex.Match(props, @"<DataStudioWolverineFloor>([^<]+)</DataStudioWolverineFloor>").Groups[1].Value;

        declared.Should().NotBeEmpty();
        WolverineVersionGuard.Floor(Module).Should().Be(Version.Parse(declared));
        WolverineVersionGuard.Floor(Module).Should().Be(new Version(7, 0, 0));
        props.Should().Contain("Version=\"[$(DataStudioWolverineVersion), 8.0.0)\"", "the module's row excludes Wolverine 8");
        WolverineVersionGuard.SupportedMajor.Should().Be(7);
    }

    [Fact]
    public void A_build_with_no_floor_is_a_defect_of_the_package_and_says_so()
    {
        FluentActions.Invoking(() => WolverineVersionGuard.Floor(WithVersion("1.0.0")))
            .Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("DataStudioWolverineFloor is missing").And.Contain("defect of the package");
        FluentActions.Invoking(() => WolverineVersionGuard.Floor(WithVersion("1.0.0", floor: "garbage")))
            .Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("DataStudioWolverineFloor is \"garbage\"");
    }

    [Theory]
    [InlineData("6.61.0")]
    [InlineData("6.99.9")]
    [InlineData("8.0.0")]
    [InlineData("8.1.2")]
    [InlineData("1.0.0")]
    public void A_wolverine_below_the_floor_or_of_another_major_is_refused_naming_the_version_found_and_the_range(string found)
    {
        InvalidOperationException refusal = FluentActions
            .Invoking(() => WolverineVersionGuard.Ensure(Version.Parse(found), new Version(7, 0, 0), "3.0.0"))
            .Should().Throw<InvalidOperationException>().Which;

        refusal.Message.Should()
            .Contain($"this application uses Wolverine {found}")
            .And.Contain("[7.0.0, 8.0.0)")
            .And.Contain("DataStudio.Wolverine 3.0.0");
    }

    [Theory]
    [InlineData("7.0.0")]
    [InlineData("7.0.1")]
    [InlineData("7.2.0")]
    [InlineData("7.99.0")]
    public void A_wolverine_at_or_above_the_floor_and_below_the_next_major_is_accepted(string found) =>
        FluentActions.Invoking(() => WolverineVersionGuard.Ensure(Version.Parse(found), new Version(7, 0, 0), "3.0.0")).Should().NotThrow();

    [Fact]
    public void A_wolverine_whose_version_cannot_be_read_passes_and_a_pre_release_counts_as_its_version()
    {
        FluentActions.Invoking(() => WolverineVersionGuard.Ensure((Version?) null, new Version(7, 0, 0), "3.0.0")).Should().NotThrow();

        WolverineVersionGuard.ParseCore("7.0.0-rc.9+abc").Should().Be(new Version(7, 0, 0));
        WolverineVersionGuard.ParseCore("7.2.1+0a1b2c").Should().Be(new Version(7, 2, 1));
        WolverineVersionGuard.ParseCore("nonsense").Should().BeNull();
        WolverineVersionGuard.ParseCore(null).Should().BeNull();
    }

    [Fact]
    public void Through_the_loaders_a_wolverine_below_the_floor_is_refused_and_one_that_is_not_loaded_is_not_the_guards_business()
    {
        AssemblyBuilder module = WithVersion("3.0.0", floor: "7.0.0");

        FluentActions.Invoking(() => WolverineVersionGuard.Ensure(module, () => WithVersion("3.0.0"), () => WithVersion("6.61.0")))
            .Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("this application uses Wolverine 6.61.0");
        FluentActions.Invoking(() => WolverineVersionGuard.Ensure(module, () => WithVersion("3.0.0"), () => WithVersion("7.2.0"))).Should().NotThrow();
        FluentActions.Invoking(() => WolverineVersionGuard.Ensure(module, () => WithVersion("3.0.0"), () => throw new FileNotFoundException())).Should().NotThrow();
    }

    /// <summary>The public <c>AddWolverine</c> and the guard name no type of Wolverine or JasperFx, so the JIT can compile them when the host's Wolverine is missing or skewed.</summary>
    [Fact]
    public void Neither_AddWolverine_nor_the_guard_names_a_type_of_wolverine_or_jasperfx()
    {
        MethodBase[] methods = [WolverineGuardedModule.Add, .. GuardIl.MethodsOf(typeof(WolverineVersionGuard))];

        methods.Should().HaveCountGreaterThan(5, "the public method, the guard's checks and its loaders are all scanned");
        methods.SelectMany(static x => GuardIl.Named(x, IsWolverineType)).Should().BeEmpty(
            "a Wolverine or JasperFx type here is resolved when the method is compiled - before the guard can run - and a skewed deployment then fails in the loader instead of with the guard's reason");
    }

    /// <summary>Anti-vacuity: the scan does see Wolverine types, in a method that is meant to hold them.</summary>
    [Fact]
    public void The_scan_finds_the_wolverine_types_where_they_are_meant_to_be()
    {
        MethodInfo parts = typeof(DataStudio.Wolverine.Services.WolverineRuntimeStoreParts).GetProperty("Main", GuardIl.Declared)!.GetMethod!;

        GuardIl.Named(parts, IsWolverineType).Should().NotBeEmpty("the runtime reading names Wolverine's types, and is nowhere near the guard");
    }

    private static AssemblyBuilder WithVersion(string informationalVersion, string? floor = null)
    {
        List<CustomAttributeBuilder> attributes =
        [
            new(typeof(AssemblyInformationalVersionAttribute).GetConstructor([typeof(string)])!, [informationalVersion]),
        ];

        if (floor is not null)
        {
            attributes.Add(new(typeof(AssemblyMetadataAttribute).GetConstructor([typeof(string), typeof(string)])!, [WolverineVersionGuard.FloorMetadataKey, floor]));
        }

        return AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("GuardProbe" + Guid.NewGuid().ToString("N")), AssemblyBuilderAccess.Run, attributes);
    }

    /// <summary>A type declared in an assembly whose name starts with <c>Wolverine</c> or <c>JasperFx</c>.</summary>
    private static bool IsWolverineType(Type type) =>
        !type.IsGenericParameter
        && type.Assembly.GetName().Name is { } name
        && (name.StartsWith("Wolverine", StringComparison.Ordinal) || name.StartsWith("JasperFx", StringComparison.Ordinal));
}

/// <summary>The Wolverine module, as <see cref="ModuleVersionGuardContract{TModule}" /> reads it.</summary>
public sealed class WolverineGuardedModule : IGuardedModule
{
    public static string PackageName => "DataStudio.Wolverine";

    public static (string Name, string Bringer)[] Required => [("DataStudio", "DataStudio.Wolverine")];

    public static Assembly ModuleAssembly => typeof(WolverineModuleOptions).Assembly;

    public static Type Guard => typeof(WolverineVersionGuard);

    public static MethodInfo Add => typeof(WolverineDataStudioBuilderExtensions).GetMethod(nameof(WolverineDataStudioBuilderExtensions.AddWolverine))!;

    public static MethodInfo AddServices => typeof(WolverineDataStudioBuilderExtensions).GetMethod("AddWolverineServices", GuardIl.Declared)!;

    public static void Ensure() => WolverineVersionGuard.Ensure();

    public static void Register(IServiceCollection services) => services.AddDataStudio().AddWolverine();

    /// <summary>With no Wolverine loaded, which is not this check's business.</summary>
    public static void Ensure(Assembly guarded, Func<string, Assembly> load) =>
        WolverineVersionGuard.Ensure(guarded, () => load("DataStudio"), static () => throw new FileNotFoundException());
}

using System.Reflection;

using DataStudio.Kafka.Dekaf;
using DataStudio.Marten.Tests.Conventions;

using Microsoft.Extensions.DependencyInjection;

namespace DataStudio.Kafka.Tests.Conventions;

/// <summary>The Dekaf driver's guard over its engine (D36), held to the contract of every package that shares the check: no public method wires the driver to another DataStudio.Kafka.Core than its own build.</summary>
public sealed class KafkaDekafVersionGuardTests : ModuleVersionGuardContract<DekafGuardedDriver>
{
    [Fact]
    public void Every_public_method_is_held_to_the_contract() =>
        typeof(KafkaDekafExtensions).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Should().BeEquivalentTo(DekafGuardedDriver.MoreEntries.Select(static x => x.Entry).Append(DekafGuardedDriver.Add));
}

/// <summary>The Dekaf driver, as <see cref="ModuleVersionGuardContract{TModule}" /> reads it.</summary>
public sealed class DekafGuardedDriver : IGuardedModule
{
    public static string PackageName => "DataStudio.Kafka.Dekaf";

    public static (string Name, string Bringer)[] Required => [("DataStudio.Kafka.Core", "DataStudio.Kafka.Dekaf")];

    public static Assembly ModuleAssembly => typeof(KafkaDekafExtensions).Assembly;

    public static Type Guard => typeof(KafkaDekafVersionGuard);

    public static MethodInfo Add => typeof(KafkaDekafExtensions).GetMethod(nameof(KafkaDekafExtensions.UseDekaf))!;

    public static MethodInfo AddServices => typeof(KafkaDekafExtensions).GetMethod("Choose", GuardIl.Declared)!;

    public static (MethodInfo Entry, MethodInfo Body)[] MoreEntries =>
    [
        (typeof(KafkaDekafExtensions).GetMethod(nameof(KafkaDekafExtensions.AddCluster))!, typeof(KafkaDekafExtensions).GetMethod("Add", GuardIl.Declared)!),
    ];

    public static bool MayNamePublicTypes => true;

    public static void Ensure() => KafkaDekafVersionGuard.Ensure();

    public static void Register(IServiceCollection services) => new KafkaEngineOptions().UseDekaf();

    public static void Ensure(Assembly guarded, Func<string, Assembly> load) => KafkaDekafVersionGuard.Ensure(guarded, () => load("DataStudio.Kafka.Core"));

    public static string NotDeployed(string package, string version, string missing, string bringer) =>
        $"{package} {version} needs {missing} {version} exactly, and this application was deployed without {missing}. The packages are released together: pin {missing} to {version}, " +
        $"or remove its PackageVersion row and let {bringer} bring it.";
}

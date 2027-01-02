using System.Reflection;

using DataStudio.Kafka.Internal;
using DataStudio.Marten.Tests.Conventions;

using Microsoft.Extensions.DependencyInjection;

namespace DataStudio.Kafka.Wolverine.Tests.Conventions;

/// <summary>The Wolverine adapter's guard over its engine (D43), held to the contract of every package that shares the check: <c>UseWolverineKafka</c> wires the adapter to no other DataStudio.Kafka.Core than its own build.</summary>
public sealed class KafkaWolverineVersionGuardTests : ModuleVersionGuardContract<GuardedAdapter>
{
    [Fact]
    public void Every_public_method_is_held_to_the_contract() =>
        typeof(KafkaWolverineExtensions).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Should().BeEquivalentTo([GuardedAdapter.Add]);
}

/// <summary>The Wolverine adapter, as <see cref="ModuleVersionGuardContract{TModule}" /> reads it.</summary>
public sealed class GuardedAdapter : IGuardedModule
{
    public static string PackageName => "DataStudio.Kafka.Wolverine";

    public static (string Name, string Bringer)[] Required => [("DataStudio.Kafka.Core", "DataStudio.Kafka.Wolverine")];

    public static Assembly ModuleAssembly => typeof(KafkaWolverineExtensions).Assembly;

    public static Type Guard => typeof(KafkaWolverineVersionGuard);

    public static MethodInfo Add => typeof(KafkaWolverineExtensions).GetMethod(nameof(KafkaWolverineExtensions.UseWolverineKafka))!;

    public static MethodInfo AddServices => typeof(KafkaWolverineExtensions).GetMethod("AddSource", GuardIl.Declared)!;

    public static bool MayNamePublicTypes => true;

    public static void Ensure() => KafkaWolverineVersionGuard.Ensure();

    public static void Register(IServiceCollection services) => new KafkaEngineOptions().UseWolverineKafka();

    public static void Ensure(Assembly guarded, Func<string, Assembly> load) => KafkaWolverineVersionGuard.Ensure(guarded, () => load("DataStudio.Kafka.Core"));

    public static string NotDeployed(string package, string version, string missing, string bringer) =>
        $"{package} {version} needs {missing} {version} exactly, and this application was deployed without {missing}. The packages are released together: pin {missing} to {version}, " +
        $"or remove its PackageVersion row and let {bringer} bring it.";
}

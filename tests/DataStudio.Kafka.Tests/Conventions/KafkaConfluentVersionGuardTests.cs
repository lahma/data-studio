using System.Reflection;

using DataStudio.Kafka.Confluent;
using DataStudio.Marten.Tests.Conventions;

using Microsoft.Extensions.DependencyInjection;

namespace DataStudio.Kafka.Tests.Conventions;

/// <summary>The Confluent driver's guard over its engine (D36), held to the contract of every package that shares the check: no public method wires the driver to another DataStudio.Kafka.Core than its own build.</summary>
public sealed class KafkaConfluentVersionGuardTests : ModuleVersionGuardContract<ConfluentGuardedDriver>
{
    [Fact]
    public void Every_public_method_is_held_to_the_contract() =>
        typeof(KafkaConfluentExtensions).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Should().BeEquivalentTo(ConfluentGuardedDriver.MoreEntries.Select(static x => x.Entry).Append(ConfluentGuardedDriver.Add));
}

/// <summary>The Confluent driver, as <see cref="ModuleVersionGuardContract{TModule}" /> reads it.</summary>
public sealed class ConfluentGuardedDriver : IGuardedModule
{
    public static string PackageName => "DataStudio.Kafka.Confluent";

    public static (string Name, string Bringer)[] Required => [("DataStudio.Kafka.Core", "DataStudio.Kafka.Confluent")];

    public static Assembly ModuleAssembly => typeof(KafkaConfluentExtensions).Assembly;

    public static Type Guard => typeof(KafkaConfluentVersionGuard);

    public static MethodInfo Add => typeof(KafkaConfluentExtensions).GetMethod(nameof(KafkaConfluentExtensions.UseConfluent))!;

    public static MethodInfo AddServices => typeof(KafkaConfluentExtensions).GetMethod("Choose", GuardIl.Declared)!;

    public static (MethodInfo Entry, MethodInfo Body)[] MoreEntries =>
    [
        .. typeof(KafkaConfluentExtensions).GetMember(nameof(KafkaConfluentExtensions.AddCluster)).Cast<MethodInfo>()
            .Select(static x => (x, typeof(KafkaConfluentExtensions).GetMethod("Add", GuardIl.Declared)!)),
        (typeof(KafkaConfluentExtensions).GetMethod(nameof(KafkaConfluentExtensions.OAuthBearerTokenRefresh))!, typeof(KafkaConfluentExtensions).GetMethod("Store", GuardIl.Declared)!),
    ];

    public static bool MayNamePublicTypes => true;

    public static void Ensure() => KafkaConfluentVersionGuard.Ensure();

    public static void Register(IServiceCollection services) => new KafkaEngineOptions().UseConfluent();

    public static void Ensure(Assembly guarded, Func<string, Assembly> load) => KafkaConfluentVersionGuard.Ensure(guarded, () => load("DataStudio.Kafka.Core"));

    public static string NotDeployed(string package, string version, string missing, string bringer) =>
        $"{package} {version} needs {missing} {version} exactly, and this application was deployed without {missing}. The packages are released together: pin {missing} to {version}, " +
        $"or remove its PackageVersion row and let {bringer} bring it.";
}

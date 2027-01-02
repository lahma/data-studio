using System.Reflection;

using DataStudio.Kafka.Internal;
using DataStudio.Marten.Tests.Conventions;

using Microsoft.Extensions.DependencyInjection;

namespace DataStudio.Kafka.Tests.Registration;

/// <summary><c>AddKafka</c>'s startup guard over the shell and the engine, held to the contract of every package that shares the check.</summary>
public sealed class KafkaCoreVersionGuardTests : ModuleVersionGuardContract<KafkaGuardedModule>;

/// <summary>The Kafka module, as <see cref="ModuleVersionGuardContract{TModule}" /> reads it.</summary>
public sealed class KafkaGuardedModule : IGuardedModule
{
    public static string PackageName => "DataStudio.Kafka";

    public static (string Name, string Bringer)[] Required =>
    [
        ("DataStudio", "DataStudio.Kafka"),
        ("DataStudio.Kafka.Core", "DataStudio.Kafka"),
    ];

    public static Assembly ModuleAssembly => typeof(KafkaOptions).Assembly;

    public static Type Guard => typeof(KafkaCoreVersionGuard);

    public static MethodInfo Add =>
        typeof(KafkaDataStudioBuilderExtensions).GetMethod(nameof(KafkaDataStudioBuilderExtensions.AddKafka), [typeof(DataStudioBuilder), typeof(Action<KafkaOptions>)])!;

    public static MethodInfo AddServices => typeof(KafkaDataStudioBuilderExtensions).GetMethod("AddKafkaServices", GuardIl.Declared)!;

    public static void Ensure() => KafkaCoreVersionGuard.Ensure();

    public static void Register(IServiceCollection services) => services.AddDataStudio().AddKafka();

    public static void Ensure(Assembly guarded, Func<string, Assembly> load) => KafkaCoreVersionGuard.Ensure(guarded, load);
}

using System.Reflection;
using System.Runtime.CompilerServices;

using DataStudio.Internal;

namespace DataStudio.Kafka.Confluent;

/// <summary>
/// Refuses to wire DataStudio.Kafka.Confluent to any DataStudio.Kafka.Core but its own build (D36, D30's discipline one assembly over). DataStudio.Kafka.Core grants this
/// assembly its internals (<c>InternalsVisibleTo</c>), so one skewed assembly is a <see cref="MissingMethodException" /> on the first internal
/// member that moved; the nuspec pins DataStudio.Kafka.Core exactly, and this is the check for the place NuGet's pin does not reach.
/// </summary>
/// <remarks>
/// <para>
/// <b>How it runs before anything of DataStudio.Kafka.Core's internals is touched.</b> The public <c>UseConfluent</c> and <c>AddCluster</c> name only DataStudio.Kafka.Core's public
/// <c>KafkaEngineOptions</c> and call <see cref="Ensure()" /> first; the body that chooses the driver - which names <c>IKafkaDriver</c> and
/// the rest - is a <see cref="MethodImplOptions.NoInlining" /> method of its own, so the JIT resolves none of it until the guard has passed.
/// <c>KafkaConfluentVersionGuardTests</c> scans the IL to keep it that way.
/// </para>
/// <para>
/// What is compared is the shared check's (<see cref="PackageBuild" />, compiled into each package from <c>src/Shared/</c>).
/// </para>
/// </remarks>
internal static class KafkaConfluentVersionGuard
{
    /// <summary>The Kafka module's engine assembly name: a string, never a type, for the reason in the remarks.</summary>
    internal const string EngineAssemblyName = "DataStudio.Kafka.Core";

    /// <summary>Throws unless the DataStudio.Kafka.Core this process loads is the build this DataStudio.Kafka.Confluent was packed with.</summary>
    /// <exception cref="InvalidOperationException">DataStudio.Kafka.Core is missing, or is another version.</exception>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Ensure() => Ensure(typeof(KafkaConfluentVersionGuard).Assembly, LoadEngine);

    /// <summary>The whole check, with the loader supplied - the seam the tests use.</summary>
    /// <param name="self">This assembly, whose version is the one required.</param>
    /// <param name="loadEngine">Loads DataStudio.Kafka.Core; may throw <see cref="FileNotFoundException" />.</param>
    /// <exception cref="InvalidOperationException">DataStudio.Kafka.Core is missing, or is another version.</exception>
    internal static void Ensure(Assembly self, Func<Assembly> loadEngine) =>
        PackageBuild.Ensure(
            self,
            loadEngine,
            static required => KafkaConfluentText.EngineNotDeployed(required, EngineAssemblyName),
            static (shownRequired, shownFound, required) => KafkaConfluentText.EngineVersionMismatch(shownRequired, shownFound, required, EngineAssemblyName));

    /// <summary>Loads DataStudio.Kafka.Core by name - the one place its name meets the loader.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Assembly LoadEngine() => Assembly.Load(new AssemblyName(EngineAssemblyName));
}

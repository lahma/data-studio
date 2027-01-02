using System.Reflection;
using System.Runtime.CompilerServices;

using DataStudio.Internal;

namespace DataStudio.Kafka.Internal;

/// <summary>
/// Refuses to start the Kafka module beside any DataStudio (the shell) or DataStudio.Kafka.Core but its own build - including none at all.
/// </summary>
/// <remarks>
/// <para>
/// What is checked is this module's (<see cref="Required" />); why, how and what it cannot cover are the shared check's (<see cref="ModuleVersionGuard" />, compiled into each
/// package from <c>src/Shared/</c>). This type and the public <c>AddKafka</c> that calls it first name no type of the packages checked, which <c>KafkaCoreVersionGuardTests</c> holds on the IL.
/// </para>
/// <para>
/// <c>KafkaOptions</c> derives from a DataStudio.Kafka.Core type, so the engine too is a package the runtime loads to compile <c>AddKafka</c> itself: a missing or older one fails in the
/// loader before this guard runs.
/// </para>
/// </remarks>
internal static class KafkaCoreVersionGuard
{
    /// <summary>The package's own name, as a refusal names it.</summary>
    internal const string PackageName = "DataStudio.Kafka";

    /// <summary>The shell's assembly name: a string, never a type, as every name here is.</summary>
    internal const string ShellAssemblyName = "DataStudio";

    /// <summary>The Kafka module's engine assembly name.</summary>
    internal const string EngineAssemblyName = "DataStudio.Kafka.Core";

    /// <summary>The packages the module is built on, each with the package whose reference brings it, in the order they are checked.</summary>
    internal static IReadOnlyList<(string Name, string Bringer)> Required { get; } =
    [
        (ShellAssemblyName, PackageName),
        (EngineAssemblyName, PackageName),
    ];

    /// <summary>Throws unless every package in <see cref="Required" /> this process loads is the build this DataStudio.Kafka was packed with.</summary>
    /// <exception cref="InvalidOperationException">Any is missing, or is another version.</exception>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Ensure() => ModuleVersionGuard.Ensure(PackageName, typeof(KafkaCoreVersionGuard).Assembly, Required);

    /// <summary>The check with the loader given - the seam the tests use.</summary>
    /// <param name="module">The module's own assembly, whose version is the one required.</param>
    /// <param name="load">Loads an assembly by name; may throw <see cref="FileNotFoundException" />.</param>
    /// <exception cref="InvalidOperationException">Any is missing, or is another version.</exception>
    internal static void Ensure(Assembly module, Func<string, Assembly> load) => ModuleVersionGuard.Ensure(PackageName, module, Required, load);
}

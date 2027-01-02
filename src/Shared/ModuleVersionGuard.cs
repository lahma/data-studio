// Linked into a package's compilation by its project (<Compile Include="../Shared/..." />); no project compiles this folder by itself.

using System.Reflection;
using System.Runtime.CompilerServices;

using Microsoft.CodeAnalysis;

namespace DataStudio.Internal;

/// <summary>
/// The startup check a module, and the Postgres engine, makes of the packages it is built on: each one loaded, and the same build as its own. It is compiled into each of them from
/// this one file, because it must run when the kit or the core is missing or is another build, so it can live in neither.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why.</b> A package is one program with the packages it is built on: they grant it their internals, so a package beside another build of one of them is a
/// <see cref="MissingMethodException" /> on the first internal signature that moved. The nuspec pins each exactly, and NuGet enforces that pin everywhere but one place: with
/// <c>CentralPackageTransitivePinningEnabled</c> and a central <c>PackageVersion</c> for one of them at another version, the resolver drops it from the graph without a diagnostic
/// - a green build and a <see cref="FileNotFoundException" /> at startup. A host that silences NU1608 and references the other version directly gets the wrong assembly, loaded.
/// </para>
/// <para>
/// <b>What the split and the scan are for.</b> A package's guard names no type of the packages it checks, and neither does the public method that calls it first: everything that does is
/// behind a <see cref="MethodImplOptions.NoInlining" /> method, so the JIT resolves none of it until the guard has passed. The assemblies are loaded by name, and this file names the base
/// class library and nothing else. Each package's version guard tests scan the IL to keep it that way, since in a test host every package is present and the same build.
/// </para>
/// <para>
/// <b>What it cannot cover.</b> A package that a public signature names is loaded by the runtime to compile the host's own call, before the guard's first line: a missing or older one
/// fails in the loader, with a <see cref="FileNotFoundException" /> that names it, and the guard answers a <em>newer</em> one, or another commit of the same version. Every module's
/// <c>Add…()</c> extends the shell's <c>DataStudioBuilder</c>, so the shell is such a package for each of them.
/// </para>
/// <para>
/// What is compared is <see cref="PackageBuild" />'s.
/// </para>
/// </remarks>
[Embedded]
internal static class ModuleVersionGuard
{
    /// <summary>Throws unless every package in <paramref name="required" /> is the build <paramref name="module" /> was packed with.</summary>
    /// <param name="package">The requiring package's name, as a refusal names it.</param>
    /// <param name="module">The requiring package's own assembly, whose version is the one required.</param>
    /// <param name="required">
    /// The packages it is built on, in the order they are checked, each with the package whose reference brings it, which a host that removes its pin lets do so.
    /// </param>
    /// <param name="load">Loads an assembly by name, or <see langword="null" /> for the runtime's own; may throw <see cref="FileNotFoundException" />.</param>
    /// <exception cref="InvalidOperationException">Any is missing, or is another build.</exception>
    internal static void Ensure(
        string package,
        Assembly module,
        IReadOnlyList<(string Name, string Bringer)> required,
        Func<string, Assembly>? load = null)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(required);

        Func<string, Assembly> loader = load ?? Load;

        foreach ((string name, string bringer) in required)
        {
            PackageBuild.Ensure(
                module,
                () => loader(name),
                version => MissingMessage(package, version, name, bringer),
                (shownVersion, shownFound, version) => MismatchMessage(package, shownVersion, shownFound, version, name, bringer));
        }
    }

    /// <summary>The refusal for a required assembly the deployment lacks.</summary>
    private static string MissingMessage(string requiringPackage, string required, string requiredName, string bringer) =>
        $"{requiringPackage} {required} needs {requiredName} {required} exactly, and this application was " +
        $"deployed without {requiredName}. The usual cause is a central PackageVersion for " +
        $"{requiredName} at another version under CentralPackageTransitivePinningEnabled: NuGet then " +
        $"drops {requiredName} from the graph without a warning. The packages are released together: pin " +
        $"{requiredName} to {required}, or remove its PackageVersion row and let {bringer} bring it.";

    /// <summary>The refusal of a required assembly that is another build.</summary>
    private static string MismatchMessage(string requiringPackage, string shownRequired, string shownFound, string required, string requiredName, string bringer) =>
        $"{requiringPackage} {shownRequired} needs {requiredName} {shownRequired} exactly, and found {requiredName} " +
        $"{shownFound}. The packages are released together and must be upgraded together: a central " +
        $"PackageVersion or a PackageReference for {requiredName} must say {required}, or be removed and let " +
        $"{bringer} bring it.";

    /// <summary>Loads an assembly by name - the one place a checked package meets the loader.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Assembly Load(string name) => Assembly.Load(new AssemblyName(name));
}

// Linked into a package's compilation by its project (<Compile Include="../Shared/..." />); no project compiles this folder by itself.

using System.Reflection;

using Microsoft.CodeAnalysis;

namespace DataStudio.Internal;

/// <summary>
/// Whether an assembly a package is built on is the same build as the package: what every startup version guard of the packages asks. It is compiled into each of them from this one file,
/// because it must run when the other package is missing or is another build, so it can live in no package they share. The sentences of a refusal are the caller's.
/// </summary>
/// <remarks>
/// <b>What it compares.</b> The informational versions. The packages are packed from one commit at one CHANGELOG version, in Release, and SourceLink appends that commit after a
/// <c>+</c>: when both assemblies are Release builds and both carry one, the whole strings must match, so the same version packed from two commits is refused too. Otherwise - a
/// Debug build, where an IDE's incremental build after a commit legitimately leaves the two on different commits, or a build from a tree with no git - only the part before the
/// <c>+</c> is compared.
/// </remarks>
[Embedded]
internal static class PackageBuild
{
    /// <summary>Throws unless the assembly <paramref name="load" /> gives is the same build as <paramref name="self" />.</summary>
    /// <param name="self">The requiring package's own assembly, whose version is the one required.</param>
    /// <param name="load">Loads the required assembly; may throw <see cref="FileNotFoundException" />. Any other failure is not a version problem and goes through as it is.</param>
    /// <param name="missing">The refusal when there is none, from the version required.</param>
    /// <param name="mismatch">
    /// The refusal of another build, from the version required and the version found as the comparison saw them (with their commits, when those were compared), and from the release version a
    /// package reference must say.
    /// </param>
    /// <exception cref="InvalidOperationException">It is missing, or is another build.</exception>
    internal static void Ensure(Assembly self, Func<Assembly> load, Func<string, string> missing, Func<string, string, string, string> mismatch)
    {
        string? own = InformationalVersion(self);
        string required = ReleaseVersion(own);
        Assembly loaded;

        try
        {
            loaded = load();
        }
        catch (FileNotFoundException e)
        {
            throw new InvalidOperationException(missing(required), e);
        }

        string? found = InformationalVersion(loaded);

        // The commits are compared only between two release builds that both carry one, and then they are named: the release version may well be the same on both sides.
        bool commits = IsReleaseBuild(self) && IsReleaseBuild(loaded) && HasBuildMetadata(own) && HasBuildMetadata(found);
        string shownRequired = commits ? own! : required;
        string shownFound = commits ? found! : ReleaseVersion(found);

        if (!string.Equals(shownRequired, shownFound, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(mismatch(shownRequired, shownFound, required));
        }
    }

    /// <summary>An assembly's informational version up to the <c>+</c>, or its assembly version without one.</summary>
    /// <param name="assembly">The assembly.</param>
    internal static string ReleaseVersion(Assembly assembly) => ReleaseVersion(InformationalVersion(assembly));

    /// <summary>An assembly's informational version as it carries it, or its assembly version when it has none.</summary>
    /// <param name="assembly">The assembly.</param>
    internal static string? InformationalVersion(Assembly assembly) =>
        assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? assembly.GetName().Version?.ToString();

    /// <summary>Whether an assembly was built in the Release configuration, as every pack of the packages is.</summary>
    private static bool IsReleaseBuild(Assembly assembly) =>
        string.Equals(
            assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration,
            "Release",
            StringComparison.OrdinalIgnoreCase);

    /// <summary>The part of an informational version before the <c>+</c> build metadata, or <c>?</c> for none.</summary>
    private static string ReleaseVersion(string? informationalVersion)
    {
        if (string.IsNullOrWhiteSpace(informationalVersion))
        {
            return "?";
        }

        int plus = informationalVersion.IndexOf('+', StringComparison.Ordinal);

        return plus < 0 ? informationalVersion : informationalVersion[..plus];
    }

    private static bool HasBuildMetadata(string? informationalVersion) =>
        informationalVersion?.Contains('+', StringComparison.Ordinal) == true;
}

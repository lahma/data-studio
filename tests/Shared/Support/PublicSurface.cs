using System.Reflection;

using PublicApiGenerator;

namespace DataStudio;

/// <summary>What a package publishes, as every suite's baseline writes it (AGENTS.md hard rule 7).</summary>
internal static class PublicSurface
{
    /// <summary>The public API of an assembly as text; nothing at all for an assembly that publishes nothing.</summary>
    public static string Of(Assembly assembly) => assembly.GeneratePublicApi(new ApiGeneratorOptions
    {
        // These say how the compiler encoded something, not what the contract is, and they churn the
        // baseline whenever an unrelated file is touched.
        ExcludeAttributes =
        [
            "System.Diagnostics.DebuggerDisplayAttribute",
            "System.Reflection.AssemblyMetadataAttribute",
            "System.Runtime.CompilerServices.CompilerGeneratedAttribute",
            "System.Runtime.CompilerServices.InternalsVisibleToAttribute",
            "System.Runtime.CompilerServices.IsReadOnlyAttribute",
            "System.Runtime.CompilerServices.NullableAttribute",
            "System.Runtime.CompilerServices.NullableContextAttribute",
            "System.Runtime.CompilerServices.RefSafetyRulesAttribute",
            "System.Runtime.Versioning.TargetFrameworkAttribute",
        ],

        // A record is not a class: it brings value equality, a copy constructor and `with`, and
        // turning one into the other breaks callers without changing a single signature.
        TreatRecordsAsClasses = false,

        ExcludeTypes = [.. assembly.GetExportedTypes().Where(IsMarkup)],
    });

    /// <summary>The public types by name, so an extra one fails with its name rather than a diff.</summary>
    public static string[] Types(Assembly assembly) =>
        [.. assembly.GetExportedTypes().Where(static x => !IsMarkup(x)).Select(static x => x.FullName!).Order(StringComparer.Ordinal)];

    /// <summary>
    /// D20: Blazor components are the studio's UI, not API anyone calls. The .razor compiler emits the class - so it cannot be made internal - along with a
    /// BuildRenderTree override whose body is the markup, so every markup edit would land in the baseline as if it were a contract change. <c>_Imports</c> is
    /// a public class whose entire content is the @using list. By name, because not every suite has Blazor.
    /// </summary>
    private static bool IsMarkup(Type type) =>
        type.Name == "_Imports" || type.GetInterface("Microsoft.AspNetCore.Components.IComponent") is not null;
}

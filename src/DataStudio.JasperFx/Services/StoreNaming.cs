using System.Text;

namespace DataStudio.StoreKit.Services;

/// <summary>How the pages name a store: written once, so the Overview and the Stores page agree.</summary>
internal static class StoreNaming
{
    /// <summary>
    /// Whether a store's key is drawn beside its display name: only when it reads differently, ignoring case. A store called "Default" under the key "default" would read twice.
    /// </summary>
    /// <param name="displayName">What a person reads.</param>
    /// <param name="key">The store's registered key.</param>
    public static bool ShowsKeyBesideName(string displayName, string key) =>
        !string.Equals(displayName, key, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// What ends a tenancy's words before a second sentence follows: a full stop and a space, or a space alone where the words already end in one (no module's words do today).
    /// </summary>
    /// <param name="words">The first sentence.</param>
    public static string SentenceEnd(string words) =>
        words.EndsWith('.') ? " " : ". ";

    /// <summary>
    /// <c>IInvoicingStore</c> reads as "Invoicing Store": the interface's leading <c>I</c> goes and the PascalCase is split, because the type name is a C# convention and the picker is for a person.
    /// </summary>
    public static string DisplayNameFor(Type serviceType)
    {
        string name = serviceType.Name;
        if (name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1]))
        {
            name = name[1..];
        }

        StringBuilder display = new(name.Length + 8);
        for (int i = 0; i < name.Length; i++)
        {
            char current = name[i];
            bool boundary = i > 0
                && char.IsUpper(current)
                && (!char.IsUpper(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1])));

            if (boundary)
            {
                display.Append(' ');
            }

            display.Append(current);
        }

        return display.ToString();
    }
}

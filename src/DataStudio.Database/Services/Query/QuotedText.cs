using System.Text;

namespace DataStudio.Database.Services.Query;

/// <summary>A quoted value of a filter or a search a visitor typed: one spelling for the row filter and for the store modules' search.</summary>
internal static class QuotedText
{
    /// <summary>
    /// Reads the quoted value that starts at <paramref name="position" />, and moves past it. A backslash takes the next character as it is, and a doubled quote is an escaped quote, the way SQL and CSV both spell it.
    /// </summary>
    /// <param name="text">What the visitor typed.</param>
    /// <param name="position">Where the opening quote is, and after the call where the value ended.</param>
    /// <param name="value">The value without its quotes, or <see langword="null" /> when the quote is never closed.</param>
    /// <param name="error">What is wrong, or <see langword="null" />.</param>
    public static bool TryRead(string text, ref int position, out string? value, out SearchGrammarError? error)
    {
        char quote = text[position];
        int start = position;
        StringBuilder builder = new();

        position++;

        while (position < text.Length)
        {
            char c = text[position];

            if (c == '\\' && position + 1 < text.Length)
            {
                builder.Append(text[position + 1]);
                position += 2;
                continue;
            }

            if (c == quote)
            {
                if (position + 1 < text.Length && text[position + 1] == quote)
                {
                    builder.Append(quote);
                    position += 2;
                    continue;
                }

                position++;
                value = builder.ToString();
                error = null;
                return true;
            }

            builder.Append(c);
            position++;
        }

        value = null;
        error = new SearchGrammarError("This " + quote + " is never closed.", start, Math.Max(text.Length - start, 1));
        return false;
    }
}

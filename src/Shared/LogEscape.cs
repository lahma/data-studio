// Linked into a package's compilation by its project (<Compile Include="../Shared/..." />); no project compiles this folder by itself.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

using Microsoft.CodeAnalysis;

namespace DataStudio.Internal;

/// <summary>
/// How a value a visitor could have typed is written into the application's log (hard rule 5): every control, format and line or paragraph separator character escaped, a backslash doubled,
/// and the whole bounded. The database core and the Kafka engine are each compiled with it, because neither may reference the other (hard rule 16); what each bounds, and at how many
/// characters, is its own (<c>StudioLogValue</c>, <c>KafkaLogValue</c>).
/// </summary>
[Embedded]
internal static class LogEscape
{
    /// <summary>Whether <paramref name="c" /> is escaped: a control, format or line or paragraph separator character.</summary>
    public static bool IsEscaped(char c) => char.GetUnicodeCategory(c) is UnicodeCategory.Control
        or UnicodeCategory.Format
        or UnicodeCategory.LineSeparator
        or UnicodeCategory.ParagraphSeparator;

    /// <summary>Whether <paramref name="c" /> is written as an escape: <see cref="IsEscaped" />, or the escape character itself.</summary>
    public static bool NeedsEscape(char c) => c == '\\' || IsEscaped(c);

    /// <summary>
    /// The escaped form of the character at <paramref name="i" /> of <paramref name="value" /> - a whole surrogate pair when it
    /// starts one - and how many characters of <paramref name="value" /> it stands for.
    /// </summary>
    /// <remarks>
    /// A backslash is doubled (wave 6), so a value that held a backslash and an <c>n</c> reads as <c>\\n</c> and never as the
    /// escaped line break <c>\n</c>.
    /// </remarks>
    private static (string Piece, int Width) Piece(string value, int i)
    {
        char c = value[i];

        if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
        {
            return (value.Substring(i, 2), 2);
        }

        if (!NeedsEscape(c))
        {
            return (c.ToString(), 1);
        }

        string escaped = c switch
        {
            '\\' => "\\\\",
            '\r' => "\\r",
            '\n' => "\\n",
            '\t' => "\\t",
            _ => "\\u" + ((int) c).ToString("X4", CultureInfo.InvariantCulture),
        };

        return (escaped, 1);
    }

    /// <summary>
    /// The escaped characters of <paramref name="value" /> from <paramref name="start" /> on while they fit in
    /// <paramref name="budget" />, and the index of the first character left out.
    /// </summary>
    public static (string Escaped, int End) Forward(string value, int start, int budget)
    {
        StringBuilder safe = new(Math.Min(value.Length - start, budget) + 16);
        int i = start;

        while (i < value.Length)
        {
            (string piece, int width) = Piece(value, i);

            if (safe.Length + piece.Length > budget)
            {
                break;
            }

            safe.Append(piece);
            i += width;
        }

        return (safe.ToString(), i);
    }

    /// <summary>
    /// The escaped characters at the end of <paramref name="value" />, back to no earlier than <paramref name="floor" />, while
    /// they fit in <paramref name="budget" />, and the index of the first character kept.
    /// </summary>
    public static (string Escaped, int Start) Backward(string value, int floor, int budget)
    {
        List<string> pieces = [];
        int length = 0;
        int i = value.Length;

        while (i > floor)
        {
            // A low surrogate whose high surrogate is also past the floor is one character with it, never half of one.
            int at = i - 1;
            if (char.IsLowSurrogate(value[at]) && at - 1 >= floor && char.IsHighSurrogate(value[at - 1]))
            {
                at--;
            }

            (string piece, _) = Piece(value, at);

            if (length + piece.Length > budget)
            {
                break;
            }

            pieces.Add(piece);
            length += piece.Length;
            i = at;
        }

        pieces.Reverse();
        return (string.Concat(pieces), i);
    }

    /// <summary>
    /// <paramref name="value" />, escaped; one that does not fit in <paramref name="max" /> is cut there, and ends with <c>…</c> and how long it was. <see langword="null" /> stays so.
    /// </summary>
    [return: NotNullIfNotNull(nameof(value))]
    public static string? Bounded(string? value, int max)
    {
        if (value is null)
        {
            return null;
        }

        if (value.Length <= max && !value.Any(NeedsEscape))
        {
            return value;
        }

        (string kept, int end) = Forward(value, 0, max);

        return end == value.Length
            ? kept
            : kept + "… (" + value.Length.ToString("N0", CultureInfo.InvariantCulture) + " characters)";
    }
}

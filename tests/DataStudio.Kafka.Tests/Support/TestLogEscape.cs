using System.Globalization;

namespace DataStudio.Kafka.Tests.Support;

/// <summary>
/// Which characters a log value must never carry raw: a control, format or line or paragraph separator character. The suite's own statement of the rule, so
/// that a test does not ask the code it tests (<c>src/Shared/LogEscape.cs</c>).
/// </summary>
public static class TestLogEscape
{
    /// <summary>Whether <paramref name="c" /> is written as an escape.</summary>
    /// <param name="c">The character.</param>
    public static bool IsEscaped(char c) => char.GetUnicodeCategory(c) is UnicodeCategory.Control
        or UnicodeCategory.Format
        or UnicodeCategory.LineSeparator
        or UnicodeCategory.ParagraphSeparator;
}

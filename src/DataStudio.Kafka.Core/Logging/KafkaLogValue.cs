using System.Diagnostics.CodeAnalysis;

using DataStudio.Internal;

namespace DataStudio.Kafka.Core.Logging;

/// <summary>
/// A value a visitor could have typed, made safe to write into the application's log: every control, format and line or paragraph
/// separator character escaped, a backslash doubled, and the whole bounded (decision 11, F9).
/// </summary>
/// <remarks>
/// The escaping is <see cref="LogEscape" />'s, the one the database packages' log values go through too. Escaped, never dropped, so an operator sees that a value had a line break in it, as
/// <c>\n</c>.
/// </remarks>
internal static class KafkaLogValue
{
    /// <summary>The most characters a logged name keeps - a cluster key, a topic, a group.</summary>
    public const int MaxLength = 256;

    /// <summary>The most characters a logged sentence keeps - librdkafka's own text.</summary>
    public const int MaxTextLength = 4_000;

    /// <summary><paramref name="value" />, escaped and bounded at <see cref="MaxLength" />; <see langword="null" /> stays so.</summary>
    /// <param name="value">A name.</param>
    [return: NotNullIfNotNull(nameof(value))]
    public static string? Cap(string? value) => LogEscape.Bounded(value, MaxLength);

    /// <summary><paramref name="text" />, escaped and bounded at <see cref="MaxTextLength" />; <see langword="null" /> stays so.</summary>
    /// <param name="text">A sentence.</param>
    [return: NotNullIfNotNull(nameof(text))]
    public static string? CapText(string? text) => LogEscape.Bounded(text, MaxTextLength);
}

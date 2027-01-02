using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using DataStudio.Internal;

namespace DataStudio.Database.Services;

/// <summary>
/// A value a visitor could have typed, made safe to write into the application's log (wave 6): every control, format and
/// line or paragraph separator character escaped, and the whole bounded - as the Activity ring's target is
/// (<c>SqlConsoleService.Target</c>), but escaping rather than dropping what it cannot print.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why.</b> A refused scope is what the visitor asked for, not what exists: <c>?store=</c> and <c>?db=</c> are the
/// address's, and a refusal (9203, 9205, the 9201 that records it) logs them before anything has resolved them. Uncapped,
/// one request writes a log line of any length; with a line break in it, it writes a second line that reads as the
/// application's own (log forging); with a bidirectional override, a line that does not read as it is. So the audit and
/// refusal events - 9200 to 9205, 9235, 9236, 9245 and 9452 through the dispatchers every call goes through
/// (<c>StudioLog.Dispatchers.cs</c>, <c>StudioLog.HealthActions.cs</c>, <c>StudioLog.StatementsPage.cs</c>), 9209 and 9265 through the store module's log
/// wrappers, and LINQ mode's 9260 to 9263 through its run's <c>Logged*</c> values - take each value a visitor could have
/// shaped through here, and so does every Warning that names a value from the address: a document id, a collection alias,
/// the scope's store, database or tenant (<c>RefusalLogValuesTests</c>).
/// </para>
/// <para>
/// <b>Escaped, never dropped</b>, so an operator reading the line sees that the value had a line break in it, as
/// <c>\n</c>, rather than a value that silently differs from what was sent - and a backslash is doubled, so a value that
/// held a backslash and an <c>n</c> is not read as one that held a line break. A value cut at the bound ends with
/// <c>…</c> and says how long it was.
/// </para>
/// <para>
/// <b>Except the statement that ran.</b> 9204 records what the studio executed, so its statement is kept whole up to the
/// circuit's own receive bound and, past it, by its head and its tail (<see cref="CapStatement" />): cut at the front alone,
/// a statement padded with comment would leave what it really did out of every record. A refused statement (9205) never
/// ran, and is bounded like any other text.
/// </para>
/// </remarks>
internal static class StudioLogValue
{
    /// <summary>
    /// The most characters a logged name keeps - a user, a store key, a database id, a tenant, a target: past the Activity
    /// ring's target (two hundred characters and an ellipsis), so a target it already cut goes through as it is.
    /// </summary>
    public const int MaxLength = 256;

    /// <summary>
    /// The most characters a logged sentence keeps - a statement, a reason, an outcome, a filter: longer, because the
    /// statement is what 9204 and 9205 are about and a refusal's reason is a studio sentence that can run past a name's bound.
    /// </summary>
    public const int MaxTextLength = 4_000;

    /// <summary>
    /// The most characters 9204 keeps of the statement it says was executed: SignalR's default
    /// <c>HubOptions.MaximumReceiveMessageSize</c>, 32 KB, the most one circuit message - and so one statement - carries.
    /// </summary>
    public const int MaxStatementLength = 32_768;

    /// <summary><paramref name="value" />, escaped and bounded at <see cref="MaxLength" />; <see langword="null" /> stays so.</summary>
    /// <param name="value">A name a visitor could have typed.</param>
    [return: NotNullIfNotNull(nameof(value))]
    public static string? Cap(string? value) => LogEscape.Bounded(value, MaxLength);

    /// <summary><paramref name="text" />, escaped and bounded at <see cref="MaxTextLength" />; <see langword="null" /> stays so.</summary>
    /// <param name="text">A statement a visitor typed, or a sentence carrying what they typed.</param>
    [return: NotNullIfNotNull(nameof(text))]
    public static string? CapText(string? text) => LogEscape.Bounded(text, MaxTextLength);

    /// <summary>Whether <paramref name="c" /> is escaped: a control, format or line or paragraph separator character.</summary>
    internal static bool IsEscaped(char c) => LogEscape.IsEscaped(c);

    /// <summary>
    /// <paramref name="statement" />, escaped, and whole up to <see cref="MaxStatementLength" /> - the statement 9204 says was
    /// executed. Past it, its head and its tail, each half the bound, around a line saying how many characters were cut.
    /// </summary>
    /// <remarks>
    /// Not <see cref="CapText" />: cutting the statement that ran at 4,000 characters let a visitor pad its front with 4,000
    /// characters of comment or whitespace and keep the statement itself out of every record. The bound is the circuit's own:
    /// a statement reaches the server in one SignalR message, which <c>HubOptions.MaximumReceiveMessageSize</c> bounds at
    /// 32 KB by default, so under that default nothing that ran is cut. A host that raised the bound gets both ends, padding
    /// at the front and at the back alike, and the count of what is missing between them.
    /// </remarks>
    /// <param name="statement">The statement the studio executed.</param>
    [return: NotNullIfNotNull(nameof(statement))]
    public static string? CapStatement(string? statement)
    {
        if (statement is null)
        {
            return null;
        }

        if (statement.Length <= MaxStatementLength && !statement.Any(LogEscape.NeedsEscape))
        {
            return statement;
        }

        int budget = MaxStatementLength / 2;
        (string head, int headEnd) = LogEscape.Forward(statement, 0, budget);

        if (headEnd == statement.Length)
        {
            return head;
        }

        (string tail, int tailStart) = LogEscape.Backward(statement, headEnd, budget);

        if (tailStart == headEnd)
        {
            return head + tail;
        }

        return head
            + " … (" + (tailStart - headEnd).ToString("N0", CultureInfo.InvariantCulture)
            + " of " + statement.Length.ToString("N0", CultureInfo.InvariantCulture) + " characters cut) … "
            + tail;
    }
}

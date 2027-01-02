using System.Globalization;
using System.Text;
using System.Text.Json;

namespace DataStudio.StoreKit.Services.Documents;

/// <summary>Where a JSON failure happened, for a sentence about an edit or a stored document.</summary>
internal static class JsonFailurePlace
{
    /// <summary>Where in the document a JSON failure happened, when the exception knows.</summary>
    public static string Of(Exception exception)
    {
        if (exception is not JsonException json)
        {
            return string.Empty;
        }

        StringBuilder builder = new();

        if (!string.IsNullOrEmpty(json.Path))
        {
            builder.Append(" at ").Append(json.Path);
        }

        if (json.LineNumber.HasValue)
        {
            builder.Append(builder.Length == 0 ? " at " : ", ")
                .Append("line ")
                .Append(json.LineNumber.Value.ToString(CultureInfo.InvariantCulture));

            if (json.BytePositionInLine.HasValue)
            {
                builder.Append(", column ")
                    .Append(json.BytePositionInLine.Value.ToString(CultureInfo.InvariantCulture));
            }
        }

        return builder.ToString();
    }
}

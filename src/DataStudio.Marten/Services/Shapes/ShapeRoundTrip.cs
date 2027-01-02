using System.Text;
using Marten;
using Marten.Schema;

namespace DataStudio.Marten.Services.Shapes;

/// <summary>
/// One stored document through the store's own serializer and back (D-SHAPE S5): <c>FromJson(type, stream)</c> into the row's
/// concrete type, <c>ToJson</c> of the result, and a <see cref="ShapeDiff" /> of the two.
/// </summary>
/// <remarks>
/// <see cref="DataStudio.Marten.Services.Documents.DocumentWriteService" />'s deserialization path, in a helper of this folder's own so that the write service is never
/// edited for a read: there is no string overload on Marten's serializer, so the JSON goes in as UTF-8 over a
/// <see cref="MemoryStream" />. Nothing here keeps an exception message.
/// </remarks>
internal static class ShapeRoundTrip
{
    /// <summary>Round-trips one document.</summary>
    /// <param name="serializer">The store's serializer, <c>store.Options.Serializer()</c>.</param>
    /// <param name="documentType">The collection's mapping.</param>
    /// <param name="rowAlias">The row's <c>mt_doc_type</c>, when the table has the column; <see langword="null" /> otherwise.</param>
    /// <param name="storedJson">The row's <c>data</c> as text.</param>
    /// <param name="compare">The comparison, for a test that needs it to throw; <see cref="ShapeDiff.Compare(string, string)" /> otherwise.</param>
    public static ShapeItemResult Check(
        ISerializer serializer,
        IDocumentType documentType,
        string? rowAlias,
        string storedJson,
        Func<string, string, IReadOnlyList<ShapeMember>>? compare = null)
    {
        ArgumentNullException.ThrowIfNull(serializer);
        ArgumentNullException.ThrowIfNull(documentType);
        ArgumentNullException.ThrowIfNull(storedJson);

        Type type = documentType.DocumentType;

        if (!string.IsNullOrWhiteSpace(rowAlias))
        {
            try
            {
                type = documentType.TypeFor(rowAlias);
            }
            catch (ArgumentOutOfRangeException)
            {
                return new ShapeItemResult(
                    documentType.DocumentType.Name,
                    documentType.DocumentType.FullName,
                    ShapeFailureDescriber.Of(ShapeFailureKind.UnknownSubclass, nameof(ArgumentOutOfRangeException), rowAlias),
                    []);
            }
        }

        return ShapeItemResult.Of(
            type,
            storedJson,
            () =>
            {
                using MemoryStream stream = new(Encoding.UTF8.GetBytes(storedJson), writable: false);
                return serializer.FromJson(type, stream);
            },
            serializer.ToJson,
            compare);
    }
}

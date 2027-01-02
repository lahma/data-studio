namespace DataStudio.StoreKit.Services.Shapes;

/// <summary>What the round trip of one stored document found.</summary>
/// <param name="TypeName">The concrete type's short name; the collection's root type for an unknown subclass.</param>
/// <param name="FullTypeName">The concrete type's full name.</param>
/// <param name="Failure">Why the document could not be checked, or <see langword="null" />.</param>
/// <param name="Members">What the document and its round trip disagree about; empty when it failed.</param>
internal sealed record ShapeItemResult(
    string TypeName,
    string? FullTypeName,
    ShapeFailure? Failure,
    IReadOnlyList<ShapeMember> Members)
{
    /// <summary>
    /// One stored document through the store's own serializer and back, and a <see cref="ShapeDiff" /> of the two. Nothing here keeps an exception message.
    /// </summary>
    /// <param name="type">The row's concrete type.</param>
    /// <param name="storedJson">The row's JSON as text.</param>
    /// <param name="read">The store's serializer reading that JSON into the type.</param>
    /// <param name="write">The store's serializer writing the document again.</param>
    /// <param name="compare">The comparison, for a test that needs it to throw; <see cref="ShapeDiff.Compare(string, string)" /> otherwise.</param>
    public static ShapeItemResult Of(
        Type type,
        string storedJson,
        Func<object?> read,
        Func<object, string> write,
        Func<string, string, IReadOnlyList<ShapeMember>>? compare)
    {
        string name = type.Name;
        string? fullName = type.FullName;

        object? document;

        try
        {
            document = read();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new ShapeItemResult(name, fullName, ShapeFailureDescriber.Describe(ShapeFailureKind.Unreadable, exception, storedJson), []);
        }

        if (document is null)
        {
            return new ShapeItemResult(name, fullName, ShapeFailureDescriber.Of(ShapeFailureKind.ReadAsNothing, string.Empty), []);
        }

        string roundTripped;

        try
        {
            roundTripped = write(document);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new ShapeItemResult(name, fullName, ShapeFailureDescriber.Describe(ShapeFailureKind.NotWritable, exception, storedJson), []);
        }

        try
        {
            return new ShapeItemResult(name, fullName, null, (compare ?? ((stored, read) => ShapeDiff.Compare(stored, read)))(storedJson, roundTripped));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Nested deeper than the canonicalizer reads, or anything else one odd document does to the comparison: the item loaded, the comparison could not be made, and that is this item's finding.
            return new ShapeItemResult(name, fullName, ShapeFailureDescriber.Of(ShapeFailureKind.NotWritable, exception.GetType().Name), []);
        }
    }
}

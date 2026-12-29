using Microsoft.JSInterop;

namespace DataStudio.Services;

/// <summary>
/// What a page hands the visitor beside the screen: a text for the clipboard, or a file to save. It is content the page has already read, so it is asked first whether the visitor may still have the studio; no page calls the browser for
/// this itself (<c>HandOverConventionTests</c>).
/// </summary>
/// <remarks>Interop that is lost throws here as from any other interop call: the caller catches it with <see cref="StudioLiveUpdates.IsInteropUnavailable" />.</remarks>
/// <param name="admission">Whether the visitor may still have the studio.</param>
/// <param name="jsRuntime">The circuit's browser.</param>
internal sealed class StudioHandOver(IStudioAdmission admission, IJSRuntime jsRuntime)
{
    /// <summary>Puts a text on the clipboard. Answers <see langword="false" /> when the browser refused, or when the visitor is not admitted any more.</summary>
    /// <param name="text">The text.</param>
    /// <param name="cancellationToken">Cancelled when the page is gone.</param>
    public ValueTask<bool> CopyTextAsync(string? text, CancellationToken cancellationToken = default) =>
        CallAsync("martenStudio.clipboard.copyText", [text], cancellationToken);

    /// <summary>Offers a text as a file to save. Answers <see langword="false" /> when the browser refused, or when the visitor is not admitted any more.</summary>
    /// <param name="fileName">The name the browser offers.</param>
    /// <param name="mediaType">The media type of <paramref name="content" />.</param>
    /// <param name="content">The file's text.</param>
    /// <param name="cancellationToken">Cancelled when the page is gone.</param>
    public ValueTask<bool> SaveTextAsync(string fileName, string mediaType, string? content, CancellationToken cancellationToken = default) =>
        CallAsync("martenStudio.download.text", [fileName, mediaType, content], cancellationToken);

    private async ValueTask<bool> CallAsync(string identifier, object?[] arguments, CancellationToken cancellationToken)
    {
        if (!await admission.StillAdmitsAsync(cancellationToken))
        {
            return false;
        }

        // A call that is given a token has no time limit of its own, so one is given only when there is something to cancel.
        return cancellationToken.CanBeCanceled
            ? await jsRuntime.InvokeAsync<bool>(identifier, cancellationToken, arguments)
            : await jsRuntime.InvokeAsync<bool>(identifier, arguments);
    }
}

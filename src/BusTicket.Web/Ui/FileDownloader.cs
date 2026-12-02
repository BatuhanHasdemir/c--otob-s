using BusTicket.Web.Api;
using Microsoft.JSInterop;

namespace BusTicket.Web.Ui;

/// <summary>Hands a file to the browser's download flow.</summary>
public interface IFileDownloader
{
    ValueTask SaveAsync(DownloadedFile file);
}

/// <summary><see cref="IFileDownloader"/> through wwwroot/js/download.js (blob URL + temporary link).</summary>
public sealed class BrowserFileDownloader(IJSRuntime js) : IFileDownloader, IAsyncDisposable
{
    private Task<IJSObjectReference>? _module;

    // byte[] crosses the interop boundary as a Uint8Array (no base64 round trip).
    public async ValueTask SaveAsync(DownloadedFile file) =>
        await (await ModuleAsync()).InvokeVoidAsync("saveFile", file.FileName, file.ContentType, file.Content);

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await (await _module).DisposeAsync();
        }
    }

    private Task<IJSObjectReference> ModuleAsync() =>
        _module ??= js.InvokeAsync<IJSObjectReference>("import", "./js/download.js").AsTask();
}

using Avalonia.Input;
using Avalonia.Input.Platform;

namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>The clipboard. There is only one application, so the data itself is kept, not a copy of it.</summary>
internal sealed class MemoryClipboard : IClipboard
{
    private IAsyncDataTransfer? _data;

    public Task ClearAsync() => SetDataAsync(null);

    public Task SetDataAsync(IAsyncDataTransfer? dataTransfer)
    {
        if (!ReferenceEquals(_data, dataTransfer))
        {
            _data?.Dispose();
            _data = dataTransfer;
        }

        return Task.CompletedTask;
    }

    public Task FlushAsync() => Task.CompletedTask;

    public Task<IAsyncDataTransfer?> TryGetDataAsync() => Task.FromResult(_data);

    public Task<IAsyncDataTransfer?> TryGetInProcessDataAsync() => Task.FromResult(_data);
}

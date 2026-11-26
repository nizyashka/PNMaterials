using Microsoft.UI.Xaml.Controls;

namespace PNMaterialsClient.Services;

public sealed class CardOpeningService
{
    private CancellationTokenSource? _pendingOpening;

    public async Task<bool> ShowAsync(ContentDialog dialog, Func<CancellationToken, Task<bool>> loadAsync, CancellationToken pageToken = default)
    {
        if (pageToken.IsCancellationRequested)
            return false;

        using (var source = CancellationTokenSource.CreateLinkedTokenSource(pageToken))
        {
            var previousOpening = _pendingOpening;
            _pendingOpening = source;

            try
            {
                previousOpening?.Cancel();

                var token = source.Token;

                if (!await loadAsync(token) || token.IsCancellationRequested)
                    return false;
            }
            catch (OperationCanceledException) when (source.IsCancellationRequested)
            {
                return false;
            }
            finally
            {
                if (ReferenceEquals(_pendingOpening, source))
                    _pendingOpening = null;
            }
        }

        await dialog.ShowAsync();
        return true;
    }
}

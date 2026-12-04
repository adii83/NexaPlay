using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace NexaPlay.Presentation.Helpers;

internal static class SteamRestartDialog
{
    internal static async Task ShowAsync(XamlRoot root, Func<Task> restart)
    {
        var busy = true;
        var dialog = new ContentDialog { XamlRoot = root, Title = "Sedang memproses...", Content = "Mohon tunggu." };
        dialog.Closing += (_, args) => args.Cancel = busy;
        var shown = dialog.ShowAsync();
        try { await restart(); dialog.Title = "Berhasil"; dialog.Content = GameOperationFeedback.RestartSteamSuccess; }
        catch (Exception ex) { dialog.Title = "Restart Steam Gagal"; dialog.Content = GameOperationFeedback.FailureMessage(ex.Message); }
        finally { busy = false; dialog.CloseButtonText = "Mengerti"; }
        await shown;
    }
}

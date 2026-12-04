using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using NexaPlay.Presentation.ViewModels;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;

namespace NexaPlay.Presentation.Views.Pages;

public sealed partial class SettingsPage : Page
{
    private SettingsViewModel? _vm;
    private bool _pluginReady;
    private bool _refreshingPlugin;
    private bool _changingPlugin;
    public SettingsViewModel? ViewModel => _vm;

    public static Visibility BoolToVis(bool value) =>
        value ? Visibility.Visible : Visibility.Collapsed;
    public static Visibility InverseBoolToVis(bool value) => BoolToVis(!value);

    public SettingsPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _vm = ((App)App.Current).GetRequiredService<SettingsViewModel>();
        DataContext = _vm;
        await _vm.LoadAsync();
        _vm.Plugin.Changed += OnPluginChanged;
        RefreshPlugin();
        _pluginReady = true;
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _pluginReady = false;
        if (_vm is not null) _vm.Plugin.Changed -= OnPluginChanged;
        base.OnNavigatedFrom(e);
    }
    private void OnPluginChanged() => DispatcherQueue.TryEnqueue(RefreshPlugin);
    private void RefreshPlugin()
    {
        _refreshingPlugin = true;
        try
        {
            _vm?.ApplyPluginStatus();
            PluginMasterSwitch.IsChecked = _vm?.PluginEnabled == true;
            PluginGamesSwitch.IsOn = _vm?.PluginSteamGamesOn == true;
            PluginCloudSwitch.IsOn = _vm?.PluginCloudFixOn == true;
        }
        finally { _refreshingPlugin = false; }
    }
    private async Task ChangePluginAsync(Func<Task> action)
    {
        if (!_pluginReady || _refreshingPlugin || _changingPlugin || _vm is null || !_vm.CanChangePlugin) return;
        _changingPlugin = true;
        try { await action(); }
        catch { /* The service retains pending changes; keep async UI events non-fatal. */ }
        finally { _changingPlugin = false; RefreshPlugin(); }
    }
    private async void OnPluginMasterClicked(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var enabled = PluginMasterSwitch.IsChecked == true;
        await ChangePluginAsync(() => _vm.UpdatePluginAsync(enabled: enabled));
        RefreshPlugin();
    }
    private async void OnPluginGamesToggled(object sender, RoutedEventArgs e)
    {
        if (_vm is null || ! _vm.PluginEnabled || PluginGamesSwitch.IsOn == _vm.PluginSteamGames) return;
        await ChangePluginAsync(() => _vm.UpdatePluginAsync(steamGames: PluginGamesSwitch.IsOn));
    }
    private async void OnPluginCloudToggled(object sender, RoutedEventArgs e)
    {
        if (_vm is null || ! _vm.PluginEnabled || PluginCloudSwitch.IsOn == _vm.PluginCloudFix) return;
        await ChangePluginAsync(() => _vm.UpdatePluginAsync(cloudFix: PluginCloudSwitch.IsOn));
    }
    private async void OnPluginHealthClicked(object sender, RoutedEventArgs e) => await ChangePluginAsync(() => _vm!.CheckPluginHealthAsync());

    // ── License ──────────────────────────────────────────────────

    private async void OnActivateClicked(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        await _vm.ActivateLicenseAsync();
        ShowActivationStatus();
    }

    private async void OnDeactivateClicked(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        await _vm.DeactivateLicenseAsync();
        ShowActivationStatus();
    }

    private void ShowActivationStatus()
    {
        if (_vm is null) return;
        // ActivationMessage is data-bound in XAML via {Binding ActivationMessage}
    }

    private void OnCopyLicenseKeyClicked(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_vm?.CurrentLicense?.Key))
        {
            var dataPackage = new DataPackage();
            dataPackage.SetText(_vm.CurrentLicense.Key);
            Clipboard.SetContent(dataPackage);
        }
    }

    private void OnCopyDeviceIdClicked(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_vm?.DeviceId))
        {
            var dataPackage = new DataPackage();
            dataPackage.SetText(_vm.DeviceId);
            Clipboard.SetContent(dataPackage);
        }
    }

    // ── Steam ─────────────────────────────────────────────────────

    private async void OnScanLibraryClicked(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        await _vm.ScanSteamLibraryAsync();
    }

    private async void OnRestartSteamClicked(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        await _vm.RestartSteamAsync();
        RefreshPlugin();
    }

    // ── Windows Defender ──────────────────────────────────────────

    private async void OnDetectAntivirusClicked(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        await _vm.DetectAntivirusAsync();
    }

    // ── Cache ─────────────────────────────────────────────────────

    private async void OnClearCacheClicked(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var result = await _vm.ClearMetadataCacheAsync();
        
        var dialog = new ContentDialog
        {
            Title = result.Success ? "Berhasil" : "Gagal",
            Content = result.Message,
            CloseButtonText = "OK",
            XamlRoot = this.XamlRoot,
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 17, 17, 17))
        };
        await dialog.ShowAsync();
    }

    private async void OnClearDataClicked(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        
        var dialog = new ContentDialog
        {
            Title = "Clear Data",
            Content = "Apakah Anda yakin ingin menghapus semua data lokal (cache, status, file konfigurasi) dan merestart aplikasi? Tindakan ini tidak dapat dibatalkan.",
            PrimaryButtonText = "Ya, Hapus",
            CloseButtonText = "Batal",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = this.XamlRoot,
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 17, 17, 17))
        };

        // Override resource for primary button to make it white with hover transparency
        dialog.Resources["AccentButtonBackground"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255));
        dialog.Resources["AccentButtonForeground"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0, 0, 0));
        dialog.Resources["AccentButtonBackgroundPointerOver"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(204, 255, 255, 255));
        dialog.Resources["AccentButtonForegroundPointerOver"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0, 0, 0));
        dialog.Resources["AccentButtonBackgroundPressed"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(153, 255, 255, 255));
        dialog.Resources["AccentButtonForegroundPressed"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0, 0, 0));

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            await _vm.ClearAllDataAndRestartAsync();
        }
    }

    private async void OnLoadGamesClicked(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        LoadingOverlay.Visibility = Visibility.Visible;
        var result = await _vm.LoadGamesAsync();
        LoadingOverlay.Visibility = Visibility.Collapsed;

        var dialog = new ContentDialog
        {
            Title = result.Success ? "Proses Selesai" : "Proses Gagal",
            Content = result.Message,
            CloseButtonText = "Tutup",
            XamlRoot = this.XamlRoot,
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 17, 17, 17))
        };
        await dialog.ShowAsync();
    }

    private async void OnCheckForUpdatesClicked(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        await _vm.CheckForUpdatesAsync(force: true);

        if (_vm.IsUpdateAvailable)
        {
            await ShowUpdateAvailableDialogAsync();
            return;
        }

        await ShowStyledDialogAsync(
            "Update Check",
            _vm.UpdateStatusMessage,
            closeButtonText: "Tutup");
    }

    private async void OnInstallUpdateClicked(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        await ShowUpdateAvailableDialogAsync();
    }

    private async Task ShowUpdateAvailableDialogAsync()
    {
        if (_vm is null || !_vm.IsUpdateAvailable)
        {
            return;
        }

        var content = new StackPanel
        {
            Spacing = 16
        };

        content.Children.Add(new TextBlock
        {
            Text = $"Versi baru { _vm.LatestAppVersion } tersedia.",
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255)),
            FontSize = 18,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        });

        content.Children.Add(new TextBlock
        {
            Text = $"Versi saat ini {_vm.CurrentAppVersion}. NexaPlay akan mengunduh installer, menutup aplikasi, lalu membuka setup agar Anda bisa melanjutkan proses install manual.",
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 160, 160, 160)),
            TextWrapping = TextWrapping.Wrap
        });

        if (_vm.UpdateReleaseNotes.Count > 0)
        {
            content.Children.Add(new TextBlock
            {
                Text = "Release Notes",
                Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255)),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            });

            foreach (var note in _vm.UpdateReleaseNotes)
            {
                content.Children.Add(new TextBlock
                {
                    Text = $"• {note}",
                    Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 160, 160, 160)),
                    TextWrapping = TextWrapping.Wrap
                });
            }
        }

        var dialog = CreateStyledDialog(
            "Update Tersedia",
            content,
            primaryButtonText: "Update Sekarang",
            closeButtonText: "Nanti");
        dialog.DefaultButton = ContentDialogButton.Primary;

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            try
            {
                await _vm.InstallUpdateAsync();
            }
            catch (Exception ex)
            {
                await ShowStyledDialogAsync(
                    "Update Gagal",
                    $"NexaPlay tidak bisa memulai proses update.\n\n{ex.Message}",
                    closeButtonText: "Tutup");
            }
        }
    }

    private async Task ShowStyledDialogAsync(string title, string message, string closeButtonText)
    {
        var dialog = CreateStyledDialog(title, new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 160, 160, 160))
        }, closeButtonText: closeButtonText);

        await dialog.ShowAsync();
    }

    private ContentDialog CreateStyledDialog(
        string title,
        object content,
        string? primaryButtonText = null,
        string? closeButtonText = null)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = content,
            PrimaryButtonText = primaryButtonText ?? string.Empty,
            CloseButtonText = closeButtonText ?? string.Empty,
            XamlRoot = this.XamlRoot,
            DefaultButton = ContentDialogButton.Close,
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 17, 17, 17))
        };

        dialog.Resources["ContentDialogBackground"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 17, 17, 17));
        dialog.Resources["ContentDialogBorderBrush"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 34, 34, 34));
        dialog.Resources["ContentDialogForeground"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255));
        dialog.Resources["AccentButtonBackground"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255));
        dialog.Resources["AccentButtonForeground"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0, 0, 0));
        dialog.Resources["AccentButtonBackgroundPointerOver"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(220, 255, 255, 255));
        dialog.Resources["AccentButtonForegroundPointerOver"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0, 0, 0));
        dialog.Resources["AccentButtonBackgroundPressed"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(180, 255, 255, 255));
        dialog.Resources["AccentButtonForegroundPressed"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0, 0, 0));
        dialog.Resources["ButtonForeground"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255));
        dialog.Resources["ButtonBackground"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(0, 0, 0, 0));

        return dialog;
    }
}

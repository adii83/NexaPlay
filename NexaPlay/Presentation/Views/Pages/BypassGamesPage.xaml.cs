using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml;
using NexaPlay.Contracts.Services;
using NexaPlay.Contracts.Navigation;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Helpers;
using NexaPlay.Presentation.Helpers;
using NexaPlay.Presentation.ViewModels;
using NexaPlay.Presentation.Views.Dialogs;
using System.ComponentModel;
using System.Collections.Generic;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NexaPlay.Presentation.Views.Pages;

public sealed partial class BypassGamesPage : Page
{
    public BypassGamesViewModel ViewModel { get; }
    private readonly INavigationService _nav;
    private readonly ILicenseService _licenseService;
    private readonly ISteamSharingNoticeService _sharingNotice;
    private readonly IAppLogService _log;
    private CancellationTokenSource? _pageCts;
    private Task<bool>? _noticeEntryTask;
    private SteamSharingRulesDialog? _noticeDialog;
    private int _lastColumns = -1;
    private DispatcherTimer? _gridResizeDebounceTimer;

    public BypassGamesPage()
    {
        ViewModel = ((App)App.Current).GetRequiredService<BypassGamesViewModel>();
        _nav      = ((App)App.Current).GetRequiredService<INavigationService>();
        _licenseService = ((App)App.Current).GetRequiredService<ILicenseService>();
        _sharingNotice = ((App)App.Current).GetRequiredService<ISteamSharingNoticeService>();
        _log = ((App)App.Current).GetRequiredService<IAppLogService>();
        InitializeComponent();
        DataContext = ViewModel;
        SetupGridResizeDebounce();
        ViewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(BypassGamesViewModel.DisplayGames))
                DispatcherQueue.TryEnqueue(() => FindDescendant<ScrollViewer>(GamesGrid)?.ChangeView(null, 0, null, true));
        };
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _pageCts = new CancellationTokenSource();
        var ct = _pageCts.Token;
        _noticeEntryTask = null;
        try
        {
            if (e.NavigationMode != NavigationMode.Back)
                ViewModel.SetCategory(e.Parameter is string category && !string.IsNullOrWhiteSpace(category) ? category : "all");
            if (SteamSharingCategories.IsSteamCategory(ViewModel.ActiveCategory))
            {
                var accepted = await EnsureSteamSharingEntryAsync(ct);
                ct.ThrowIfCancellationRequested();
                if (!accepted) { LeaveUnacceptedSteamSharing(); return; }
            }
            else _sharingNotice.EndVisit();

            await ViewModel.LoadAsync();
            ct.ThrowIfCancellationRequested();
            if (ApplyGamesGridLayout() && _lastColumns > 0)
                ViewModel.UpdateGridColumns(_lastColumns);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _log.Log("SharingNotice", $"Listing entry failed ({ex.GetType().Name}).");
            if (!ct.IsCancellationRequested && SteamSharingCategories.IsSteamCategory(ViewModel.ActiveCategory))
                LeaveUnacceptedSteamSharing();
        }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _pageCts?.Cancel();
        _noticeDialog?.Hide();
        _pageCts?.Dispose();
        _pageCts = null;
        _gridResizeDebounceTimer?.Stop();
        ViewModel.CancelPendingWork();
        base.OnNavigatedFrom(e);
    }

    private Task<bool> EnsureSteamSharingEntryAsync(CancellationToken ct) =>
        _noticeEntryTask ??= ConfirmSteamSharingEntryAsync(ct);

    private async Task<bool> ConfirmSteamSharingEntryAsync(CancellationToken ct)
    {
        if (!await _sharingNotice.NeedsAcknowledgementAsync(ct)) return true;
        await WaitForPageRootAsync(ct);
        var dialog = new SteamSharingRulesDialog { XamlRoot = XamlRoot };
        _noticeDialog = dialog;
        try
        {
            var result = await dialog.ShowAsync();
            ct.ThrowIfCancellationRequested();
            if (result != ContentDialogResult.Primary || !dialog.HasRead) return false;
            var saved = await _sharingNotice.AcknowledgeAsync(dialog.HasRead, dialog.SuppressTwoDays, ct);
            ct.ThrowIfCancellationRequested();
            if (!saved && _sharingNotice.IsVisitAccepted)
                await LicenseAccessDialogHelper.ShowAsync(XamlRoot, "Pengingat Belum Tersimpan",
                    "Anda tetap bisa melanjutkan. Pilihan pengingat belum dapat disimpan dan mungkin muncul kembali.", "\uE946");
            return _sharingNotice.IsVisitAccepted;
        }
        finally
        {
            if (ReferenceEquals(_noticeDialog, dialog)) _noticeDialog = null;
        }
    }

    private async Task WaitForPageRootAsync(CancellationToken ct)
    {
        if (XamlRoot is not null) return;
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RoutedEventHandler handler = (_, _) => ready.TrySetResult();
        Loaded += handler;
        try
        {
            if (XamlRoot is null) await ready.Task.WaitAsync(ct);
            ct.ThrowIfCancellationRequested();
        }
        finally { Loaded -= handler; }
    }

    private void LeaveUnacceptedSteamSharing()
    {
        _sharingNotice.EndVisit();
        var previous = Frame?.BackStack.LastOrDefault()?.SourcePageType;
        if (_nav.CanGoBack && previous != typeof(BypassGamesPage) && previous != typeof(BypassGameDetailPage))
            _nav.GoBack();
        else _nav.Navigate<HomePage>();
    }

    private async void OnSharingRulesClicked(object sender, RoutedEventArgs e)
    {
        if (_noticeDialog is not null || _pageCts is null) return;
        var dialog = new SteamSharingRulesDialog(readOnly: true) { XamlRoot = XamlRoot };
        _noticeDialog = dialog;
        try { await dialog.ShowAsync(); }
        catch (Exception ex) { _log.Log("SharingNotice", $"Rules could not be reopened ({ex.GetType().Name})."); }
        finally { if (ReferenceEquals(_noticeDialog, dialog)) _noticeDialog = null; }
    }

    private void GamesGrid_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        var image = FindDescendant<Image>(args.ItemContainer.ContentTemplateRoot);
        if (image is null) return;
        if (args.InRecycleQueue || args.Phase == 0)
        {
            image.Source = null;
            var root = args.ItemContainer.ContentTemplateRoot as FrameworkElement;
            if (root?.FindName("HoverTitleLayer") is UIElement hover)
            {
                hover.Opacity = 0;
                if (hover.RenderTransform is TranslateTransform transform) transform.Y = 14;
            }
        }
        if (args.InRecycleQueue) return;
        if (args.Phase == 0)
            args.RegisterUpdateCallback(GamesGrid_ContainerContentChanging);
        else if (args.Item is NexaPlay.Core.Models.FixEntry entry)
            image.Source = ToImageSource(entry.PosterUrl);
    }

    private void GamesGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var changed = ApplyGamesGridLayout(e.NewSize.Width);
        if (!changed)
        {
            return;
        }

        _gridResizeDebounceTimer?.Stop();
        _gridResizeDebounceTimer?.Start();
    }

    private void SetupGridResizeDebounce()
    {
        _gridResizeDebounceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(220)
        };
        _gridResizeDebounceTimer.Tick += (s, e) =>
        {
            _gridResizeDebounceTimer?.Stop();
            if (GamesGrid is null || _lastColumns <= 0)
                return;

            var scrollViewer = FindDescendant<ScrollViewer>(GamesGrid);
            if (scrollViewer is null)
                return;

            var previousVerticalOffset = scrollViewer.VerticalOffset;
            ViewModel.UpdateGridColumns(_lastColumns);
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                scrollViewer.ChangeView(null, previousVerticalOffset, null, true);
            });
        };
    }

    private bool ApplyGamesGridLayout(double? newWidth = null)
    {
        if (GamesGrid is null)
            return false;

        var availableWidth = newWidth ?? GamesGrid.ActualWidth;
        if (availableWidth <= 0)
            return false;

        const double minCardWidth = 150;
        const double maxCardWidth = 280;
        const double itemMargin = 8;
        const double interItemGap = itemMargin * 2; // 16px
        const int minColumns = 3;
        const int maxColumns = 6;

        var columns = availableWidth switch
        {
            >= 1100 => 6,
            >= 880  => 5,
            >= 680  => 4,
            _       => 3
        };
        columns = Math.Clamp(columns, minColumns, maxColumns);

        var slotWidth = (availableWidth / columns) - 0.2;
        slotWidth = Math.Min(slotWidth, maxCardWidth + interItemGap);
        slotWidth = Math.Max(slotWidth, minCardWidth + interItemGap);

        var cardWidth = Math.Clamp(slotWidth - interItemGap, minCardWidth, maxCardWidth);
        var cardHeight = Math.Round(cardWidth * 1.5, 2);

        if (GamesGrid.ItemsPanelRoot is not ItemsWrapGrid wrapGrid)
            return false;

        wrapGrid.ItemWidth  = slotWidth;
        wrapGrid.ItemHeight = cardHeight + interItemGap;
        wrapGrid.MaximumRowsOrColumns = columns;

        var changed = _lastColumns != columns;
        _lastColumns = columns;
        return changed;
    }

    // ── Navigation ───────────────────────────────────────────────────────────

    private async void OnGameCardClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: NexaPlay.Core.Models.FixEntry selectedEntry })
        {
            if (selectedEntry.IsSteamType)
            {
                try
                {
                    if (_pageCts is null) return;
                    var ct = _pageCts.Token;
                    if (!await EnsureSteamSharingEntryAsync(ct)) return;
                    ct.ThrowIfCancellationRequested();
                    var license = await _licenseService.LoadAsync();
                    ct.ThrowIfCancellationRequested();
                    if (!license.IsValid)
                    {
                        await LicenseAccessDialogHelper.ShowLicenseInvalidAsync(XamlRoot);
                        return;
                    }

                    if (!license.IsPremium)
                    {
                        await LicenseAccessDialogHelper.ShowPremiumFeatureAsync(XamlRoot);
                        return;
                    }
                }
                catch (OperationCanceledException) { return; }
                catch
                {
                    await LicenseAccessDialogHelper.ShowVerificationFailedAsync(XamlRoot);
                    return;
                }
            }

            _nav.Navigate<BypassGameDetailPage>((selectedEntry.AppId, selectedEntry));
        }
    }

    // ── Hover Effects ────────────────────────────────────────────────────────

    private void GameCard_PointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (sender is Button btn && btn.Content is FrameworkElement root)
        {
            if (root.FindName("HoverTitleLayer") is UIElement titleLayer)
            {
                var fade = new DoubleAnimation
                {
                    To = 1,
                    Duration = TimeSpan.FromMilliseconds(200),
                    EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
                };
                var storyboard = new Storyboard();
                Storyboard.SetTarget(fade, titleLayer);
                Storyboard.SetTargetProperty(fade, "Opacity");

                if (titleLayer.RenderTransform is TranslateTransform trans)
                {
                    var slide = new DoubleAnimation
                    {
                        To = 0,
                        Duration = TimeSpan.FromMilliseconds(250),
                        EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
                    };
                    Storyboard.SetTarget(slide, trans);
                    Storyboard.SetTargetProperty(slide, "Y");
                    storyboard.Children.Add(slide);
                }

                storyboard.Children.Add(fade);
                storyboard.Begin();
            }
        }
    }

    private void GameCard_PointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (sender is Button btn && btn.Content is FrameworkElement root)
        {
            if (root.FindName("HoverTitleLayer") is UIElement titleLayer)
            {
                var fade = new DoubleAnimation
                {
                    To = 0,
                    Duration = TimeSpan.FromMilliseconds(200),
                    EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseIn }
                };
                var storyboard = new Storyboard();
                Storyboard.SetTarget(fade, titleLayer);
                Storyboard.SetTargetProperty(fade, "Opacity");

                if (titleLayer.RenderTransform is TranslateTransform trans)
                {
                    var slide = new DoubleAnimation
                    {
                        To = 14,
                        Duration = TimeSpan.FromMilliseconds(250),
                        EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseIn }
                    };
                    Storyboard.SetTarget(slide, trans);
                    Storyboard.SetTargetProperty(slide, "Y");
                    storyboard.Children.Add(slide);
                }

                storyboard.Children.Add(fade);
                storyboard.Begin();
            }
        }
    }

    // ── Static converters for x:Bind ────────────────────────────────────────

    public static Microsoft.UI.Xaml.Visibility BoolToVis(bool v) =>
        v ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;

    public static Microsoft.UI.Xaml.Visibility InverseBoolToVis(bool v) =>
        v ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;

    public static Microsoft.UI.Xaml.Visibility IsSteamMode(string? category) =>
        SteamSharingCategories.IsSteamCategory(category)
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;

    public static Microsoft.UI.Xaml.Visibility IsThirdPartyMode(string? category) =>
        SteamSharingCategories.IsSteamCategory(category)
            ? Microsoft.UI.Xaml.Visibility.Collapsed
            : Microsoft.UI.Xaml.Visibility.Visible;

    public static ImageSource? ToImageSource(string? raw)
    {
        if (!ImageUriResolver.TryCreate(raw, out var uri)) return null;
        try
        {
            return new BitmapImage
            {
                DecodePixelType = DecodePixelType.Logical,
                DecodePixelWidth = 280,
                UriSource = uri
            };
        }
        catch { return null; }
    }

    // Category Buttons Styling
    public static Brush CategoryButtonBackground(string activeCategory, string currentCategory) =>
        activeCategory == currentCategory ? new SolidColorBrush(Microsoft.UI.Colors.White) : new SolidColorBrush(Windows.UI.Color.FromArgb(0xFF, 0x12, 0x12, 0x12));

    public static Brush CategoryButtonForeground(string activeCategory, string currentCategory) =>
        activeCategory == currentCategory ? new SolidColorBrush(Microsoft.UI.Colors.Black) : new SolidColorBrush(Microsoft.UI.Colors.White);

    public static Brush PageButtonBackground(bool selected) =>
        new SolidColorBrush(selected ? Microsoft.UI.Colors.White : Windows.UI.Color.FromArgb(255, 18, 18, 18));
    public static Brush PageButtonForeground(bool selected) =>
        new SolidColorBrush(selected ? Microsoft.UI.Colors.Black : Microsoft.UI.Colors.White);

    private void OnCategoryClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string categoryId)
        {
            ViewModel.SetCategory(categoryId);
        }
    }

    private static T? FindDescendant<T>(DependencyObject? root) where T : DependencyObject
    {
        if (root is null)
            return null;

        var queue = new Queue<DependencyObject>();
        queue.Enqueue(root);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current is T match)
                return match;

            var childCount = VisualTreeHelper.GetChildrenCount(current);
            for (var i = 0; i < childCount; i++)
            {
                queue.Enqueue(VisualTreeHelper.GetChild(current, i));
            }
        }
        return null;
    }
}

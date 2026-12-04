using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Web.WebView2.Core;
using NexaPlay.Contracts.Navigation;
using NexaPlay.Contracts.Services;
using NexaPlay.Core.Helpers;
using NexaPlay.Presentation.Helpers;
using NexaPlay.Presentation.ViewModels;
using NexaPlay.Presentation.Views.Controls;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using Windows.System;
using Windows.Storage.Pickers;

namespace NexaPlay.Presentation.Views.Pages;

public sealed partial class BypassGameDetailPage : Page
{
    public BypassGameDetailViewModel ViewModel { get; }
    private readonly INavigationService _nav;
    private readonly IAppLogService _log;
    private Storyboard? _shimmerStoryboard;
    private Storyboard? _heroShimmerStoryboard;
    private Storyboard? _topIconShimmerStoryboard;
    private bool _tutorialWebViewInitialized;
    private int _tutorialPlaybackVersion;
    private bool _tutorialVirtualHostMapped;
    private bool _isPageActive;
    private bool _denuvoNoticeShown;
    private SteamSharingWebPanel? _denuvoHelpPanel;
    private Button? _denuvoHelpInvoker;
    private SteamSharingWebPanel? _reportInvoker;
    private System.Threading.CancellationTokenSource? _detailLoadCts;
    private BitmapImage? _heroBitmap;
    private int _nextHeroCandidate;

    public BypassGameDetailPage()
    {
        ViewModel = ((App)App.Current).GetRequiredService<BypassGameDetailViewModel>();
        _nav = ((App)App.Current).GetRequiredService<INavigationService>();
        _log = ((App)App.Current).GetRequiredService<IAppLogService>();
        InitializeComponent();
        DenuvoPlayGuide.HelpTopicsAvailable += ShowDenuvoHelpTopics;
        DenuvoWebsiteAccount.HelpTopicsAvailable += ShowDenuvoHelpTopics;
        DenuvoWebsiteAccount.ReportRequested += ShowAccountReport;
        WebsitePanel.ReportRequested += ShowAccountReport;
        DataContext = ViewModel;
        ViewModel.ConfirmAsync = ShowConfirmAsync;
        ViewModel.SelectFolderAsync = SelectManualFolderAsync;
        ViewModel.ShowDialogAsync = ShowInfoDialogAsync;
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        Unloaded += OnPageUnloaded;
        Loaded += OnPageLoaded;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _isPageActive = true;
        _denuvoNoticeShown = false;
        _detailLoadCts = new System.Threading.CancellationTokenSource();
        try
        {
            if (e.Parameter is ValueTuple<int, Core.Models.FixEntry?> payload)
                await ViewModel.LoadAsync(payload.Item1, payload.Item2, _detailLoadCts.Token);
            else if (e.Parameter is int appId)
                await ViewModel.LoadAsync(appId, _detailLoadCts.Token);
            if (ViewModel.IsAccessDenied)
            {
                if (_nav.CanGoBack) _nav.GoBack();
                else _nav.Navigate<BypassGamesPage>(SteamSharingCategories.BypassId);
                return;
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex)
        {
            _log.Log("BypassDetail", $"Detail load failed ({ex.GetType().Name}).");
        }

        await ShowDenuvoNoticeIfNeededAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _isPageActive = false;
        ViewModel.CancelSteamGuardCode();
        ViewModel.CancelBypass();
        _detailLoadCts?.Cancel();
        _detailLoadCts?.Dispose();
        _detailLoadCts = null;
        WebsitePanel.ReleaseBrowser();
        DenuvoWebsiteAccount.ReleaseBrowser();
        DenuvoPlayGuide.ReleaseBrowser();
        CloseDenuvoHelp();
        CloseDenuvoTextGuide();
        ReleaseHeroBitmap();
        base.OnNavigatedFrom(e);
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        UpdateWebsiteLayout();
        UpdateSteamSharingLayout();
        UpdateHeroCandidates();
        await ShowDenuvoNoticeIfNeededAsync();
    }

    private void UpdateWebsiteLayout()
    {
        var showFullWebsite = ViewModel.ShowFullWebsitePanel;
        DetailLayoutGrid.Margin = new Thickness(56, 16, 56, showFullWebsite ? 0 : 116);
        DetailScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
    }

    private void SteamSharingContentGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (Math.Abs(e.NewSize.Width - e.PreviousSize.Width) >= 1) UpdateSteamSharingLayout();
    }

    private void ShowDenuvoHelpTopics(IReadOnlyList<SteamSharingHelpTopic> topics)
    {
        if (!_isPageActive || !ViewModel.UseDenuvoLayout) return;
        DenuvoHelpItems.ItemsSource = topics;
        DenuvoHelpCard.Visibility = Visibility.Visible;
    }

    private async void DenuvoHelp_Click(object sender, RoutedEventArgs e)
    {
        var appId = DenuvoPlayGuide.AppId > 0 ? DenuvoPlayGuide.AppId : ViewModel.WebsiteAppId;
        if (_denuvoHelpPanel is not null || !_isPageActive || !ViewModel.UseDenuvoLayout || appId <= 0) return;
        _denuvoHelpInvoker = sender as Button;
        var panel = new SteamSharingWebPanel
        {
            HelpTopic = _denuvoHelpInvoker?.Tag as string ?? string.Empty,
            AppAccess = DenuvoPlayGuide.AppAccess,
            AppId = appId,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Height = 240
        };
        _denuvoHelpPanel = panel;
        panel.HelpClosed += CloseDenuvoHelp;
        DetailScrollViewer.IsHitTestVisible = false;
        UpdateHelpBounds(ActualWidth, ActualHeight);
        DenuvoHelpOverlay.Children.Add(panel);
        DenuvoHelpOverlay.Visibility = Visibility.Visible;
        await panel.ShowHelpAsync();
    }

    private void DenuvoHelpOverlay_Tapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, DenuvoHelpOverlay)) CloseDenuvoHelp();
    }

    private async void ShowAccountReport(SteamSharingWebPanel source,string accountId)
    {
        if (_denuvoHelpPanel is not null || !_isPageActive) return;
        _reportInvoker = source;
        var panel = new SteamSharingWebPanel
        {
            ReportAccountId = accountId, NativeAccount = source.NativeAccount,
            AppAccess = source.AppAccess, AppId = source.AppId,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, Height = 480
        };
        _denuvoHelpPanel = panel;
        panel.HelpClosed += CloseDenuvoHelp;
        DetailScrollViewer.IsHitTestVisible = false;
        UpdateHelpBounds(ActualWidth,ActualHeight);
        DenuvoHelpOverlay.Children.Add(panel);
        DenuvoHelpOverlay.Visibility = Visibility.Visible;
        await panel.ShowHelpAsync();
    }

    private void DenuvoHelpOverlay_SizeChanged(object sender, SizeChangedEventArgs e) =>
        UpdateHelpBounds(e.NewSize.Width, e.NewSize.Height);

    private void UpdateHelpBounds(double width, double height)
    {
        if (_denuvoHelpPanel is not { } panel) return;
        panel.Width = Math.Clamp(width - 28, 160, 540);
        panel.MaxHeight = Math.Max(120, Math.Floor(height * .85));
    }

    private void DenuvoHelpOverlay_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape) return;
        e.Handled = true;
        CloseDenuvoHelp();
    }

    private void CloseDenuvoHelp()
    {
        if (_denuvoHelpPanel is not { } panel) return;
        _denuvoHelpPanel = null;
        panel.HelpClosed -= CloseDenuvoHelp;
        panel.ReleaseBrowser();
        DenuvoHelpOverlay.Children.Remove(panel);
        DenuvoHelpOverlay.Visibility = Visibility.Collapsed;
        DetailScrollViewer.IsHitTestVisible = true;
        if (_isPageActive) _denuvoHelpInvoker?.Focus(FocusState.Programmatic);
        _denuvoHelpInvoker = null;
        if (_isPageActive) _reportInvoker?.Focus(FocusState.Programmatic);
        _reportInvoker = null;
    }

    private void UpdateSteamSharingLayout()
    {
        if (SteamSharingUsageCard is null) return;
        DenuvoHelpCard.Visibility = BoolToVis(ViewModel.UseDenuvoLayout && ViewModel.ShowWebsiteAccountPanel);

        var useDenuvoLayout = ViewModel.UseDenuvoLayout;
        var videoOnRight = DenuvoTutorialVideoHost.Children.Contains(SteamSharingTutorialVideoCard);
        if (useDenuvoLayout && !videoOnRight)
        {
            SteamSharingAccountColumn.Children.Remove(SteamSharingTutorialVideoCard);
            DenuvoTutorialVideoHost.Children.Add(SteamSharingTutorialVideoCard);
        }
        else if (!useDenuvoLayout && videoOnRight)
        {
            DenuvoTutorialVideoHost.Children.Remove(SteamSharingTutorialVideoCard);
            SteamSharingAccountColumn.Children.Add(SteamSharingTutorialVideoCard);
        }
        var guideIsInLeftColumn = SteamSharingTextGuide.Children.Contains(SteamSharingUsageCard);
        if (useDenuvoLayout && !guideIsInLeftColumn)
        {
            SteamSharingTutorialColumn.Children.Remove(SteamSharingUsageCard);
            SteamSharingTextGuide.Children.Add(SteamSharingUsageCard);
        }
        else if (!useDenuvoLayout && guideIsInLeftColumn)
        {
            SteamSharingTextGuide.Children.Remove(SteamSharingUsageCard);
            SteamSharingTutorialColumn.Children.Add(SteamSharingUsageCard);
        }

        var stackColumns = useDenuvoLayout && SteamSharingContentGrid.ActualWidth < 768;
        UpdateSteamSharingAccountLayout(useDenuvoLayout && ViewModel.ShowLegacySteamSection);
        SteamSharingAccountColumn.Spacing = useDenuvoLayout ? 14 : 24;
        SteamSharingTutorialVideoCard.Background = useDenuvoLayout ? SteamSharingAccountCard.Background : null;
        SteamSharingTutorialVideoCard.BorderThickness = new Thickness(useDenuvoLayout ? 1 : 0);
        SteamSharingTutorialVideoCard.Padding = new Thickness(useDenuvoLayout ? 17 : 0);
        SteamSharingTutorialVideoTitle.FontSize = useDenuvoLayout ? 13 : 20;
        DenuvoVideoHeaderBorder.BorderThickness = new Thickness(0, 0, 0, useDenuvoLayout ? 1 : 0);
        DenuvoVideoHeaderBorder.Padding = new Thickness(0, 0, 0, useDenuvoLayout ? 12 : 0);
        SteamSharingTutorialVideoTitle.Text = useDenuvoLayout ? "Cara Main Di Akun Sendiri Dengan Akun Sharing" : ViewModel.TutorialVideoTitle;
        SteamSharingTutorialVideoIcon.Visibility = DenuvoVideoHint.Visibility = BoolToVis(useDenuvoLayout);
        DenuvoTextGuideButton.Visibility = BoolToVis(useDenuvoLayout);
        var videoColumnWidth = stackColumns ? SteamSharingContentGrid.ActualWidth : (SteamSharingContentGrid.ActualWidth - 18) / 1.72;
        SteamSharingTutorialPreview.Height = useDenuvoLayout ? Math.Max(120, (videoColumnWidth - 36) * 9 / 16) : 240;
        SteamSharingContentGrid.ColumnSpacing = useDenuvoLayout ? 18 : 28;
        SteamSharingContentGrid.ColumnDefinitions[0].Width = new GridLength(useDenuvoLayout ? .72 : 3, GridUnitType.Star);
        SteamSharingContentGrid.ColumnDefinitions[1].Width = new GridLength(useDenuvoLayout ? 1 : 4, GridUnitType.Star);
        SteamSharingTextGuide.Visibility = BoolToVis(useDenuvoLayout);
        SteamSharingUsageCard.Background = useDenuvoLayout ? null : SteamSharingAccountCard.Background;
        SteamSharingUsageCard.BorderThickness = new Thickness(useDenuvoLayout ? 0 : 1);
        SteamSharingUsageCard.Padding = new Thickness(useDenuvoLayout ? 0 : 20);
        SteamSharingTutorialColumn.Visibility = InverseBoolToVis(useDenuvoLayout);
        SteamSharingDirectPlayGuide.Visibility = BoolToVis(useDenuvoLayout);
        Grid.SetColumnSpan(SteamSharingAccountColumn, stackColumns ? 2 : 1);
        Grid.SetRow(SteamSharingDirectPlayGuide, stackColumns ? 1 : 0);
        Grid.SetColumn(SteamSharingDirectPlayGuide, stackColumns ? 0 : 1);
        Grid.SetColumnSpan(SteamSharingDirectPlayGuide, stackColumns ? 2 : 1);
        SteamSharingDirectPlayGuide.Margin = new Thickness(0, stackColumns ? 18 : 0, 0, 0);
    }

    private void DenuvoDirectPlay_Expanding(Expander sender,ExpanderExpandingEventArgs args) =>
        DenuvoPlayGuide.Visibility = Visibility.Visible;

    private void DenuvoDirectPlay_Collapsed(Expander sender,ExpanderCollapsedEventArgs args) =>
        DenuvoPlayGuide.Visibility = Visibility.Collapsed;

    private void DenuvoTextGuide_Click(object sender,RoutedEventArgs args)
    {
        if (!ViewModel.UseDenuvoLayout || _denuvoHelpPanel is not null) return;
        DenuvoTextGuideOverlay.Visibility = Visibility.Visible;
        UpdateTextGuideBounds();
        DenuvoTextGuideScroll.ChangeView(null,0,null,true);
        DetailScrollViewer.IsHitTestVisible = false;
        DenuvoTextGuideCloseButton.Focus(FocusState.Programmatic);
    }

    private void UpdateTextGuideBounds()
    {
        DenuvoTextGuideSurface.Width = Math.Clamp(ActualWidth-56,160,720);
        DenuvoTextGuideSurface.MaxHeight = Math.Max(160,ActualHeight*.85);
        DenuvoTextGuideScroll.MaxHeight = Math.Max(100,ActualHeight*.85-70);
    }

    private void DenuvoTextGuideOverlay_SizeChanged(object sender,SizeChangedEventArgs args) => UpdateTextGuideBounds();
    private void DenuvoTextGuideClose_Click(object sender,RoutedEventArgs args) => CloseDenuvoTextGuide();
    private void DenuvoTextGuideOverlay_Tapped(object sender,Microsoft.UI.Xaml.Input.TappedRoutedEventArgs args)
    { if (ReferenceEquals(args.OriginalSource,DenuvoTextGuideOverlay)) CloseDenuvoTextGuide(); }
    private void DenuvoTextGuide_KeyDown(object sender,Microsoft.UI.Xaml.Input.KeyRoutedEventArgs args)
    {
        if(args.Key!=VirtualKey.Escape)return;
        args.Handled=true;CloseDenuvoTextGuide();
    }

    private void CloseDenuvoTextGuide()
    {
        if(DenuvoTextGuideOverlay.Visibility!=Visibility.Visible)return;
        DenuvoTextGuideOverlay.Visibility=Visibility.Collapsed;
        DetailScrollViewer.IsHitTestVisible=true;
        if(_isPageActive)DenuvoTextGuideButton.Focus(FocusState.Programmatic);
    }

    private void UpdateSteamSharingAccountLayout(bool useDenuvoLayout)
    {
        SteamSharingCodeCard.Visibility = BoolToVis(useDenuvoLayout && ViewModel.ShowDapatkanKode);
        var codeIsInOwnCard = ReferenceEquals(SteamSharingCodeCard.Child, SteamSharingCodeSection);
        if (useDenuvoLayout == codeIsInOwnCard) return;

        if (useDenuvoLayout)
        {
            SteamSharingAccountDetails.Children.Remove(SteamSharingCodeSection);
            SteamSharingCodeCard.Child = SteamSharingCodeSection;
            SteamSharingLegacyCodeRow.Children.Remove(SteamSharingGenerateCodeButton);
            SteamSharingCodeAction.Content = SteamSharingGenerateCodeButton;
        }
        else
        {
            SteamSharingCodeCard.Child = null;
            SteamSharingAccountDetails.Children.Insert(
                SteamSharingAccountDetails.Children.IndexOf(SteamSharingReportDivider), SteamSharingCodeSection);
            SteamSharingCodeAction.Content = null;
            SteamSharingLegacyCodeRow.Children.Add(SteamSharingGenerateCodeButton);
        }

        SteamSharingAccountCard.Padding = new Thickness(useDenuvoLayout ? 17 : 18);
        SteamSharingAccountCard.CornerRadius = new CornerRadius(useDenuvoLayout ? 9 : 12);
        SteamSharingAccountCard.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, useDenuvoLayout ? (byte)19 : (byte)20,
            useDenuvoLayout ? (byte)19 : (byte)20, useDenuvoLayout ? (byte)19 : (byte)20));
        SteamSharingAccountDetails.Spacing = useDenuvoLayout ? 9 : 16;
        Grid.SetColumnSpan(SteamSharingReportHint, useDenuvoLayout ? 1 : 2);
        Grid.SetRow(SteamSharingReportButton, useDenuvoLayout ? 0 : 1);
        Grid.SetColumn(SteamSharingReportButton, useDenuvoLayout ? 1 : 0);
        Grid.SetColumnSpan(SteamSharingReportButton, useDenuvoLayout ? 1 : 2);
        SteamSharingReportButton.Margin = new Thickness(0, useDenuvoLayout ? 0 : 8, 0, 0);
        SteamSharingReportText.Text = useDenuvoLayout ? "Laporkan Masalah" : "Laporkan Akun";
        SteamSharingUsernameLabel.Text = useDenuvoLayout ? "Username Steam" : "Username";
        SteamSharingPasswordLabel.Text = useDenuvoLayout ? "Password Steam" : "Password";
        SteamSharingGenerateCodeButton.Content = useDenuvoLayout ? "Buat Kode Steam Guard" : "Dapatkan Kode";
        SteamSharingGenerateCodeButton.MinWidth = useDenuvoLayout ? 224 : 0;
        SteamSharingGenerateCodeButton.MinHeight = useDenuvoLayout ? 42 : 0;
        SteamSharingGenerateCodeButton.Margin = useDenuvoLayout ? new Thickness(0, 0, 0, 16) : new Thickness(0);
        StyleSharingField(SteamSharingUsernameField, SteamSharingUsernameLabel, SteamSharingUsernameValue, SteamSharingCopyUsername, useDenuvoLayout);
        StyleSharingField(SteamSharingPasswordField, SteamSharingPasswordLabel, SteamSharingPasswordValue, SteamSharingCopyPassword, useDenuvoLayout);
    }

    private static void StyleSharingField(Border field, TextBlock label, TextBox value, Button copy, bool useWebsiteStyle)
    {
        var outline = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 52, 52, 52));
        var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        field.Background = useWebsiteStyle ? new SolidColorBrush(Windows.UI.Color.FromArgb(255, 28, 28, 28)) : null;
        field.BorderBrush = outline;
        field.BorderThickness = new Thickness(useWebsiteStyle ? 1 : 0);
        field.Padding = useWebsiteStyle ? new Thickness(10, 8, 10, 8) : new Thickness(0);
        field.MinHeight = useWebsiteStyle ? 57 : 0;
        label.FontSize = useWebsiteStyle ? 11 : 13;
        value.Background = useWebsiteStyle ? transparent : new SolidColorBrush(Windows.UI.Color.FromArgb(255, 10, 10, 10));
        if (useWebsiteStyle)
        {
            value.FontFamily = new FontFamily("Consolas");
            value.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            value.BorderThickness = new Thickness(0);
            value.Padding = new Thickness(0);
        }
        else
        {
            value.ClearValue(Control.FontFamilyProperty);
            value.ClearValue(Control.FontWeightProperty);
            value.ClearValue(Control.BorderThicknessProperty);
            value.ClearValue(Control.PaddingProperty);
        }
        copy.Background = useWebsiteStyle ? transparent : new SolidColorBrush(Microsoft.UI.Colors.White);
        copy.Foreground = new SolidColorBrush(useWebsiteStyle ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black);
        copy.BorderThickness = new Thickness(useWebsiteStyle ? 0 : 1);
        copy.Content = useWebsiteStyle ? new FontIcon { Glyph = "\uE8C8", FontSize = 14 } : "Copy";
    }

    private async Task ShowDenuvoNoticeIfNeededAsync()
    {
        var entry = ViewModel.BypassEntry;
        if (_denuvoNoticeShown || !_isPageActive || !IsLoaded || XamlRoot is null ||
            entry is not { IsSteamType: true, HasDenuvo: true })
            return;

        // This guard is per detail visit, shared by Loaded and entry-loading callbacks.
        _denuvoNoticeShown = true;
        try
        {
            await LicenseAccessDialogHelper.ShowAsync(
                XamlRoot,
                "Perhatian: Proteksi Denuvo",
                "Game ini menggunakan proteksi Denuvo. Setiap akun memiliki batas 5 aktivasi per hari yang digunakan bersama oleh seluruh pengguna akun tersebut.\n\n" +
                "Jika game tidak dapat dijalankan atau muncul pesan error, silakan coba akun lain yang tersedia. Jika masih belum berhasil, coba lagi besok karena kuota aktivasi akun mungkin sudah habis.",
                "\uE7BA",
                "Saya Mengerti");
        }
        catch (Exception ex)
        {
            _denuvoNoticeShown = false;
            _log.Log("BypassDetail", $"Denuvo notice failed: {ex.Message}");
        }
    }

    private void RootLayout_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var width = e.NewSize.Width;
        HeroRowDefinition.Height = new GridLength(Math.Max(420, width * 1240 / 3840));

        // Update shimmer clip to match actual size
        if (ShimmerClipGeometry != null)
        {
            ShimmerClipGeometry.Rect = new Windows.Foundation.Rect(0, 0, width, e.NewSize.Height);
        }

        // Update shimmer animation range if running
        UpdateShimmerAnimation(width);
        UpdateHeroShimmerAnimation(width);
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BypassGameDetailViewModel.ShowWebsiteSection)) UpdateWebsiteLayout();
        if (e.PropertyName == nameof(BypassGameDetailViewModel.TutorialVideoTitle)) UpdateSteamSharingLayout();
        if (e.PropertyName == nameof(BypassGameDetailViewModel.BypassEntry))
        {
            DenuvoHelpCard.Visibility = Visibility.Collapsed;
            DenuvoHelpItems.ItemsSource = null;
            UpdateSteamSharingLayout();
            _ = ShowDenuvoNoticeIfNeededAsync();
        }

        if (e.PropertyName == nameof(BypassGameDetailViewModel.HeroBackgroundCandidates) && IsLoaded && _isPageActive)
            UpdateHeroCandidates();
    }

    private void ShimmerContainer_Loaded(object sender, RoutedEventArgs e)
    {
        StartShimmerAnimation();
    }

    private void ShimmerContainer_Unloaded(object sender, RoutedEventArgs e)
    {
        StopShimmerAnimation();
    }

    private void StartShimmerAnimation()
    {
        var width = RootLayout.ActualWidth > 0 ? RootLayout.ActualWidth : 1400;
        _shimmerStoryboard = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };
        var anim = new DoubleAnimation
        {
            From = -600,
            To = width + 100,
            Duration = TimeSpan.FromMilliseconds(1400),
        };
        Storyboard.SetTarget(anim, ShimmerTranslate);
        Storyboard.SetTargetProperty(anim, "X");
        _shimmerStoryboard.Children.Add(anim);
        _shimmerStoryboard.Begin();
    }

    private void UpdateShimmerAnimation(double width)
    {
        if (_shimmerStoryboard == null) return;
        _shimmerStoryboard.Stop();
        _shimmerStoryboard.Children.Clear();
        var anim = new DoubleAnimation
        {
            From = -600,
            To = width + 100,
            Duration = TimeSpan.FromMilliseconds(1400),
        };
        Storyboard.SetTarget(anim, ShimmerTranslate);
        Storyboard.SetTargetProperty(anim, "X");
        _shimmerStoryboard.Children.Add(anim);
        _shimmerStoryboard.Begin();
    }

    private void StopShimmerAnimation()
    {
        _shimmerStoryboard?.Stop();
        _shimmerStoryboard = null;
    }

    private void ShowHeroSkeleton()
    {
        if (HeroSkeletonOverlay is null || HeroImage is null) return;
        HeroSkeletonOverlay.Visibility = Visibility.Visible;
        if (HeroShimmerSweep is not null)
        {
            HeroShimmerSweep.Visibility = Visibility.Visible;
        }
        HeroImage.Visibility = Visibility.Visible;
        HeroImage.Opacity = 0;
        StartHeroShimmerAnimation();
    }

    private void HideHeroSkeleton()
    {
        if (HeroSkeletonOverlay is null || HeroImage is null) return;
        HeroImage.Visibility = Visibility.Visible;
        HeroImage.Opacity = 1;
        HeroSkeletonOverlay.Visibility = Visibility.Collapsed;
        StopHeroShimmerAnimation();
    }

    private void StartHeroShimmerAnimation()
    {
        if (HeroSkeletonOverlay is null || HeroSkeletonOverlay.Visibility != Visibility.Visible) return;

        var width = RootLayout.ActualWidth > 0 ? RootLayout.ActualWidth : 1400;
        _heroShimmerStoryboard?.Stop();
        _heroShimmerStoryboard = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };
        var anim = new DoubleAnimation
        {
            From = -560,
            To = width + 100,
            Duration = TimeSpan.FromMilliseconds(1250),
        };
        Storyboard.SetTarget(anim, HeroShimmerTranslate);
        Storyboard.SetTargetProperty(anim, "X");
        _heroShimmerStoryboard.Children.Add(anim);
        _heroShimmerStoryboard.Begin();
    }

    private void UpdateHeroShimmerAnimation(double width)
    {
        if (_heroShimmerStoryboard == null) return;
        _heroShimmerStoryboard.Stop();
        _heroShimmerStoryboard.Children.Clear();
        var anim = new DoubleAnimation
        {
            From = -560,
            To = width + 100,
            Duration = TimeSpan.FromMilliseconds(1250),
        };
        Storyboard.SetTarget(anim, HeroShimmerTranslate);
        Storyboard.SetTargetProperty(anim, "X");
        _heroShimmerStoryboard.Children.Add(anim);
        _heroShimmerStoryboard.Begin();
    }

    private void StopHeroShimmerAnimation()
    {
        _heroShimmerStoryboard?.Stop();
        _heroShimmerStoryboard = null;
    }

    private void TopIconImage_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Image image || TopIconSkeletonOverlay is null)
            return;

        image.Visibility = Visibility.Visible;
        image.Opacity = 0;
        TopIconSkeletonOverlay.Visibility = Visibility.Visible;
        StartTopIconShimmerAnimation();
    }

    private void TopIconImage_ImageOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not Image image || TopIconSkeletonOverlay is null)
            return;

        image.Visibility = Visibility.Visible;
        image.Opacity = 1;
        TopIconSkeletonOverlay.Visibility = Visibility.Collapsed;
        StopTopIconShimmerAnimation();
    }

    private void TopIconImage_ImageFailed(object sender, ExceptionRoutedEventArgs e)
    {
        if (sender is not Image image || TopIconSkeletonOverlay is null)
            return;

        image.Visibility = Visibility.Collapsed;
        image.Opacity = 0;
        TopIconSkeletonOverlay.Visibility = Visibility.Visible;
        StopTopIconShimmerAnimation();
        if (TopIconShimmerSweep is not null)
        {
            TopIconShimmerSweep.Visibility = Visibility.Collapsed;
        }
    }

    private void StartTopIconShimmerAnimation()
    {
        if (TopIconShimmerSweep is null || TopIconShimmerTranslate is null)
            return;

        TopIconShimmerSweep.Visibility = Visibility.Visible;
        _topIconShimmerStoryboard?.Stop();
        _topIconShimmerStoryboard = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };
        var anim = new DoubleAnimation
        {
            From = -26,
            To = 40,
            Duration = TimeSpan.FromMilliseconds(900)
        };
        Storyboard.SetTarget(anim, TopIconShimmerTranslate);
        Storyboard.SetTargetProperty(anim, "X");
        _topIconShimmerStoryboard.Children.Add(anim);
        _topIconShimmerStoryboard.Begin();
    }

    private void StopTopIconShimmerAnimation()
    {
        _topIconShimmerStoryboard?.Stop();
        _topIconShimmerStoryboard = null;
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        StopTutorialVideoPlayback();
        if (_nav.CanGoBack)
        {
            _nav.GoBack();
        }
    }

    private void UpdateHeroCandidates()
    {
        _nextHeroCandidate = 0;
        var candidates = ViewModel.HeroBackgroundCandidates;
        if (candidates.Count > 0 && _heroBitmap?.UriSource?.AbsoluteUri == candidates[0])
        {
            _nextHeroCandidate = 1;
            return;
        }
        LoadNextHeroCandidate();
    }

    private void LoadNextHeroCandidate()
    {
        ReleaseHeroBitmap();
        var candidates = ViewModel.HeroBackgroundCandidates;
        if (_nextHeroCandidate >= candidates.Count)
        {
            HeroImage.Opacity = 0;
            HeroSkeletonOverlay.Visibility = Visibility.Collapsed;
            StopHeroShimmerAnimation();
            return;
        }

        ShowHeroSkeleton();
        var bitmap = new BitmapImage { DecodePixelWidth = 1920 };
        bitmap.ImageOpened += HeroBitmap_ImageOpened;
        bitmap.ImageFailed += HeroBitmap_ImageFailed;
        _heroBitmap = bitmap;
        HeroImage.Source = bitmap;
        bitmap.UriSource = new Uri(candidates[_nextHeroCandidate++]);
    }

    private void HeroBitmap_ImageOpened(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(sender, _heroBitmap))
            HideHeroSkeleton();
    }

    private void HeroBitmap_ImageFailed(object sender, ExceptionRoutedEventArgs e)
    {
        if (ReferenceEquals(sender, _heroBitmap))
            LoadNextHeroCandidate();
    }

    private void ReleaseHeroBitmap()
    {
        if (_heroBitmap is null)
            return;

        _heroBitmap.ImageOpened -= HeroBitmap_ImageOpened;
        _heroBitmap.ImageFailed -= HeroBitmap_ImageFailed;
        _heroBitmap = null;
        HeroImage.Source = null;
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        CloseDenuvoHelp();
        CloseDenuvoTextGuide();
        StopTutorialVideoPlayback();
        StopHeroShimmerAnimation();
        StopTopIconShimmerAnimation();
        ReleaseHeroBitmap();
        ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
        Unloaded -= OnPageUnloaded;
    }

    private void CoverArtImage_ImageOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not Image img) return;
        img.Opacity = 1;
        if (CoverArtSkeleton is not null)
            CoverArtSkeleton.Visibility = Visibility.Collapsed;
    }

    private void CoverArtImage_ImageFailed(object sender, ExceptionRoutedEventArgs e)
    {
        if (sender is not Image img) return;
        img.Visibility = Visibility.Collapsed;
        // Keep skeleton visible as fallback
        if (CoverArtSkeleton is not null)
            CoverArtSkeleton.Visibility = Visibility.Visible;
    }

    private void CoverArtCard_PointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (CoverArtHoverOverlay is null) return;
        var sb = new Storyboard();
        var anim = new DoubleAnimation { To = 1.0, Duration = TimeSpan.FromMilliseconds(160) };
        anim.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
        Storyboard.SetTarget(anim, CoverArtHoverOverlay);
        Storyboard.SetTargetProperty(anim, "Opacity");
        sb.Children.Add(anim);
        sb.Begin();
    }

    private void CoverArtCard_PointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (CoverArtHoverOverlay is null) return;
        var sb = new Storyboard();
        var anim = new DoubleAnimation { To = 0.0, Duration = TimeSpan.FromMilliseconds(200) };
        anim.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
        Storyboard.SetTarget(anim, CoverArtHoverOverlay);
        Storyboard.SetTargetProperty(anim, "Opacity");
        sb.Children.Add(anim);
        sb.Begin();
    }

    private void BypassBtn_PointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (BypassBtnGlow is null) return;
        var sb = new Storyboard();
        var anim = new DoubleAnimation { To = 1.0, Duration = TimeSpan.FromMilliseconds(160) };
        anim.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
        Storyboard.SetTarget(anim, BypassBtnGlow);
        Storyboard.SetTargetProperty(anim, "Opacity");
        sb.Children.Add(anim);
        sb.Begin();
    }

    private void BypassBtn_PointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (BypassBtnGlow is null) return;
        var sb = new Storyboard();
        var anim = new DoubleAnimation { To = 0.0, Duration = TimeSpan.FromMilliseconds(200) };
        anim.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
        Storyboard.SetTarget(anim, BypassBtnGlow);
        Storyboard.SetTargetProperty(anim, "Opacity");
        sb.Children.Add(anim);
        sb.Begin();
    }

    private async void StartBypassBtn_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.ShowSteamSection)
        {
            return;
        }

        if (ViewModel.ShowAktivasiOfflineBadge)
        {
            OfflineActivationCheckbox.IsChecked = false;
            OfflineActivationDialog.IsPrimaryButtonEnabled = false;
            OfflineActivationDialog.XamlRoot = this.XamlRoot;
            await OfflineActivationDialog.ShowAsync();
        }
        else
        {
            await ViewModel.StartBypassGameCommand.ExecuteAsync(null);
        }
    }

    private void OfflineActivationCheckbox_Changed(object sender, RoutedEventArgs e)
    {
        OfflineActivationDialog.IsPrimaryButtonEnabled = OfflineActivationCheckbox.IsChecked == true;
    }

    private void OfflineActivationDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        _ = ViewModel.StartBypassGameCommand.ExecuteAsync(null);
    }

    private async void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn)
        {
            var origContent = btn.Content;
            var origBg = btn.Background;
            var origFg = btn.Foreground;

            btn.Content = "Copied!";
            btn.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            btn.Foreground = new SolidColorBrush(Microsoft.UI.Colors.White);

            await Task.Delay(2000);

            btn.Content = origContent;
            btn.Background = origBg;
            btn.Foreground = origFg;
        }
    }

    private async void TutorialThumbnail_Tapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        if (!_isPageActive || !ViewModel.HasTutorialVideo || TutorialOverlayWebView is null || TutorialVideoOverlayRoot is null)
            return;

        var videoId = ExtractYouTubeVideoId(ViewModel.TutorialVideoEmbedUrl);
        if (string.IsNullOrWhiteSpace(videoId)) return;
        var playbackVersion = ++_tutorialPlaybackVersion;
        // Render the host before awaiting initialization of its initially collapsed WebView.
        TutorialVideoOverlayRoot.Visibility = Visibility.Visible;
        TutorialVideoOverlayRoot.IsHitTestVisible = true;
        _log.Log("BypassDetailWebView", "Tutorial player opening.");

        try
        {
            if (!_tutorialWebViewInitialized)
            {
                var environment = await WebView2EnvironmentHelper.GetAsync();
                if (!_isPageActive || playbackVersion != _tutorialPlaybackVersion) return;
                await TutorialOverlayWebView.EnsureCoreWebView2Async(environment);
                if (!_isPageActive || playbackVersion != _tutorialPlaybackVersion) return;
                ConfigureTutorialWebView(TutorialOverlayWebView.CoreWebView2);
                _tutorialWebViewInitialized = true;
            }

            if (!_isPageActive || playbackVersion != _tutorialPlaybackVersion) return;

            var playerUrl = $"https://appassets.example/youtube-player.html?videoId={Uri.EscapeDataString(videoId)}&autoplay=1";
            TutorialOverlayWebView.Source = new Uri(playerUrl);
            _log.Log("BypassDetailWebView", "Tutorial player navigated.");
        }
        catch (Exception ex)
        {
            _log.Log("BypassDetailWebView", $"Initialization failed: {ex.GetType().Name}");
            if (playbackVersion == _tutorialPlaybackVersion) StopTutorialVideoPlayback();
            // Keep UX safe: if embed fails, user still can use watch URL from metadata.
        }
    }

    private void TutorialVideoOverlayCloseBtn_Click(object sender, RoutedEventArgs e)
    {
        StopTutorialVideoPlayback();
    }

    private void ConfigureTutorialWebView(CoreWebView2 core)
    {
        if (!_tutorialVirtualHostMapped)
        {
            var webFolder = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Web");
            core.SetVirtualHostNameToFolderMapping(
                "appassets.example",
                webFolder,
                CoreWebView2HostResourceAccessKind.DenyCors);
            _tutorialVirtualHostMapped = true;
        }

        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.AreHostObjectsAllowed = false;
        core.WebMessageReceived -= TutorialWebView_WebMessageReceived;
        core.WebMessageReceived += TutorialWebView_WebMessageReceived;
    }

    private async void TutorialWebView_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            var msg = e.TryGetWebMessageAsString();
            if (string.IsNullOrWhiteSpace(msg) || !msg.StartsWith("YT_ERROR_", StringComparison.Ordinal))
                return;

            var watch = ViewModel.TutorialVideoWatchUrl;
            if (!string.IsNullOrWhiteSpace(watch) && Uri.TryCreate(watch, UriKind.Absolute, out var uri))
            {
                await Launcher.LaunchUriAsync(uri);
            }
        }
        catch
        {
            // Swallow fallback failures; user still can close overlay.
        }
    }

    private static string? ExtractYouTubeVideoId(string? source)
    {
        if (string.IsNullOrWhiteSpace(source))
            return null;

        if (!Uri.TryCreate(source, UriKind.Absolute, out var uri))
            return null;

        if (uri.AbsolutePath.Contains("/embed/", StringComparison.OrdinalIgnoreCase))
        {
            var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            var idx = Array.FindIndex(parts, p => p.Equals("embed", StringComparison.OrdinalIgnoreCase));
            if (idx >= 0 && idx + 1 < parts.Length)
                return parts[idx + 1];
        }

        var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
        foreach (var q in query)
        {
            var kv = q.Split('=', 2);
            if (kv.Length == 2 && kv[0] == "v")
                return Uri.UnescapeDataString(kv[1]);
        }

        return null;
    }

    private void StopTutorialVideoPlayback()
    {
        ++_tutorialPlaybackVersion;
        if (TutorialVideoOverlayRoot is not null)
        {
            TutorialVideoOverlayRoot.Visibility = Visibility.Collapsed;
            TutorialVideoOverlayRoot.IsHitTestVisible = false;
        }

        if (TutorialOverlayWebView?.CoreWebView2 is not null)
        {
            TutorialOverlayWebView.CoreWebView2.Navigate("about:blank");
        }
    }

    public static Visibility BoolToVis(bool v) =>
        v ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility InverseBoolToVis(bool v) =>
        v ? Visibility.Collapsed : Visibility.Visible;

    public static bool InverseBool(bool v) => !v;

    private async Task<bool> ShowConfirmAsync(string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Peringatan Antivirus",
            Content = new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.WrapWholeWords
            },
            PrimaryButtonText = "Tetap Lanjut",
            CloseButtonText = "Batal",
            DefaultButton = ContentDialogButton.Close
        };
        ApplyBypassDialogButtonTheme(dialog);

        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary;
    }

    private async Task<string?> SelectManualFolderAsync(string message)
    {
        var info = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Pilih Folder Game",
            Content = new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.WrapWholeWords
            },
            PrimaryButtonText = "Lanjut Pilih Folder",
            CloseButtonText = "Batal",
            DefaultButton = ContentDialogButton.Primary
        };
        ApplyBypassDialogButtonTheme(info);

        var ack = await info.ShowAsync();
        if (ack != ContentDialogResult.Primary)
            throw new InvalidOperationException("Anda belum memilih folder game.");

        // Prioritas UI modern seperti GameHub screenshot: gunakan WinRT FolderPicker dulu.
        // Jika gagal di environment tertentu, fallback ke dialog legacy agar flow tetap jalan.
        try
        {
            var modernPath = await TryPickFolderWithWinRtAsync();
            if (!string.IsNullOrWhiteSpace(modernPath))
                return modernPath;
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            var fallbackPath = TryPickFolderWithWinForms();
            if (!string.IsNullOrWhiteSpace(fallbackPath))
                return fallbackPath;

            var detail = string.IsNullOrWhiteSpace(ex.Message)
                ? "Terjadi kendala sistem saat membuka dialog pemilih folder."
                : ex.Message;
            throw new InvalidOperationException($"Gagal membuka pemilih folder: {detail}");
        }

        // WinRT tidak melempar error tapi tidak ada path, coba fallback legacy.
        var legacyPath = TryPickFolderWithWinForms();
        if (!string.IsNullOrWhiteSpace(legacyPath))
            return legacyPath;

        throw new InvalidOperationException("Anda belum memilih folder game.");
    }

    private static string? TryPickFolderWithWinForms()
    {
        try
        {
            const string psScript =
                "Add-Type -AssemblyName System.Windows.Forms; " +
                "$dlg = New-Object System.Windows.Forms.OpenFileDialog; " +
                "$dlg.Title = 'Select Folder'; " +
                "$dlg.Filter = 'Folders|*.folder'; " +
                "$dlg.CheckFileExists = $false; " +
                "$dlg.ValidateNames = $false; " +
                "$dlg.FileName = 'Pilih folder instalasi game'; " +
                "if ($dlg.ShowDialog() -eq [System.Windows.Forms.DialogResult]::OK) { " +
                "  $path = Split-Path -Path $dlg.FileName -Parent; " +
                "  if ([string]::IsNullOrWhiteSpace($path)) { $path = $dlg.FileName }; " +
                "  Write-Output $path " +
                "}";

            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -STA -Command \"{psScript}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var proc = System.Diagnostics.Process.Start(psi);
            if (proc is null)
                return null;

            var output = proc.StandardOutput.ReadToEnd().Trim();
            proc.WaitForExit();
            return string.IsNullOrWhiteSpace(output) ? null : output;
        }
        catch
        {
            return null;
        }
    }

    private async Task<string?> TryPickFolderWithWinRtAsync()
    {
        var app = (App)App.Current;
        if (app.MainWindowInstance is null)
            throw new InvalidOperationException("Window aplikasi tidak tersedia untuk membuka pemilih folder.");

        var folderPicker = new FolderPicker();
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(app.MainWindowInstance);
        WinRT.Interop.InitializeWithWindow.Initialize(folderPicker, hwnd);
        folderPicker.FileTypeFilter.Add("*");

        var folder = await folderPicker.PickSingleFolderAsync();
        return folder?.Path;
    }

    private async Task ShowInfoDialogAsync(string title, string message)
    {
        var glyph = title.Contains("Premium", StringComparison.OrdinalIgnoreCase)
            ? "\uE7BA"
            : title.Contains("Valid", StringComparison.OrdinalIgnoreCase) || title.Contains("Gagal", StringComparison.OrdinalIgnoreCase)
                ? "\uEA39"
                : "\uE946";
        await LicenseAccessDialogHelper.ShowAsync(XamlRoot, title, message, glyph);
    }

    private static void ApplyBypassDialogButtonTheme(ContentDialog dialog)
    {
        dialog.Resources["SystemControlBackgroundAccentBrush"] = new SolidColorBrush(Microsoft.UI.Colors.White);
        dialog.Resources["SystemControlForegroundChromeWhiteBrush"] = new SolidColorBrush(Microsoft.UI.Colors.Black);
        dialog.Resources["SystemControlHighlightAccentBrush"] = new SolidColorBrush(Windows.UI.Color.FromArgb(38, 255, 255, 255));

        // Fallback keys across WinUI versions.
        dialog.Resources["AccentButtonBackground"] = new SolidColorBrush(Microsoft.UI.Colors.White);
        dialog.Resources["AccentButtonForeground"] = new SolidColorBrush(Microsoft.UI.Colors.Black);
        dialog.Resources["AccentButtonBackgroundPointerOver"] = new SolidColorBrush(Windows.UI.Color.FromArgb(38, 255, 255, 255));
        dialog.Resources["AccentButtonBackgroundPressed"] = new SolidColorBrush(Windows.UI.Color.FromArgb(56, 255, 255, 255));
        dialog.Resources["AccentButtonForegroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.White);
        dialog.Resources["AccentButtonForegroundPressed"] = new SolidColorBrush(Microsoft.UI.Colors.White);
    }

    public static Uri SafeUri(string? raw)
    {
        if (ImageUriResolver.TryCreate(raw, out var parsed))
            return parsed;

        return new Uri("ms-appx:///Assets/StoreLogo.png");
    }
}

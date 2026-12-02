using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Web.WebView2.Core;
using NexaPlay.Contracts.Services;
using NexaPlay.Core.Constants;
using NexaPlay.Core.Helpers;
using NexaPlay.Core.Models;
using NexaPlay.Presentation.Helpers;
using System.Text.Json;
using Windows.System;

namespace NexaPlay.Presentation.Views.Controls;

internal sealed record SteamSharingHelpTopic(string Slug, string Title);

public sealed partial class SteamSharingWebPanel : UserControl
{
    public static readonly DependencyProperty AppIdProperty = DependencyProperty.Register(
        nameof(AppId), typeof(int), typeof(SteamSharingWebPanel), new PropertyMetadata(0, OnAppIdChanged));
    public int AppId { get => (int)GetValue(AppIdProperty); set => SetValue(AppIdProperty, value); }

    public static readonly DependencyProperty AppAccessProperty = DependencyProperty.Register(
        nameof(AppAccess), typeof(SteamSharingAppAccess), typeof(SteamSharingWebPanel), new PropertyMetadata(null, OnLayoutChanged));
    public SteamSharingAppAccess? AppAccess { get => (SteamSharingAppAccess?)GetValue(AppAccessProperty); set => SetValue(AppAccessProperty, value); }

    public static readonly DependencyProperty NativeAccountProperty = DependencyProperty.Register(
        nameof(NativeAccount),typeof(FixEntry),typeof(SteamSharingWebPanel),new PropertyMetadata(null,OnLayoutChanged));
    public FixEntry? NativeAccount { get=>(FixEntry?)GetValue(NativeAccountProperty);set=>SetValue(NativeAccountProperty,value); }

    public static readonly DependencyProperty ShowAccountOnlyProperty = DependencyProperty.Register(
        nameof(ShowAccountOnly), typeof(bool), typeof(SteamSharingWebPanel), new PropertyMetadata(false, OnLayoutChanged));
    public bool ShowAccountOnly { get => (bool)GetValue(ShowAccountOnlyProperty); set => SetValue(ShowAccountOnlyProperty, value); }

    public static readonly DependencyProperty ShowGuideOnlyProperty = DependencyProperty.Register(
        nameof(ShowGuideOnly), typeof(bool), typeof(SteamSharingWebPanel), new PropertyMetadata(false, OnLayoutChanged));
    public bool ShowGuideOnly { get => (bool)GetValue(ShowGuideOnlyProperty); set => SetValue(ShowGuideOnlyProperty, value); }

    internal string? HelpTopic { get; init; }
    internal string? ReportAccountId { get; init; }
    internal event Action<IReadOnlyList<SteamSharingHelpTopic>>? HelpTopicsAvailable;
    internal event Action<SteamSharingWebPanel,string>? ReportRequested;
    internal event Action? HelpClosed;

    private bool IsOverlayPanel => HelpTopic is not null || ReportAccountId is not null;
    private bool IsReadOnlyPanel => ShowGuideOnly || HelpTopic is not null;
    private bool FitsContent => !IsOverlayPanel;
    private string AppPanel => ShowGuideOnly || HelpTopic is not null ? "guide" : ShowAccountOnly || ReportAccountId is not null ? "accounts" : "full";
    private Uri? _pageUri;
    private SteamSharingAppAccess? _effectiveAccess;
    private CancellationTokenSource? _nativeRequestCts;
    private Windows.Foundation.TypedEventHandler<CoreWebView2,CoreWebView2WebResourceRequestedEventArgs>? _nativeHandler;
    private bool _appPage;
    private bool _helpRequested;
    private string? _lastAppHostState;

    private WebView2? _browser;
    private Windows.Foundation.TypedEventHandler<CoreWebView2, CoreWebView2WebMessageReceivedEventArgs>? _messageHandler;
    private ScrollViewer? _scroll;
    private DispatcherTimer? _watchdog;
    private int _generation;
    private int _loadingAppId;
    private int _authenticationAttempts;
    private bool _ready;
    private bool _dialogOpen;
    private bool _contentMeasured;
    private double? _animatedScrollOffset;
    private long _loadStartedAt;
    private (bool Before, bool Return, int Height, int DialogTop)? _lastHostScroll;

    public SteamSharingWebPanel()
    {
        InitializeComponent();
        SizeChanged += (_, _) => SendHostScrollState();
        Loaded += async (_, _) =>
        {
            if (!IsOverlayPanel) await LoadAsync();
        };
        Unloaded += (_, _) =>
        {
            if (!IsOverlayPanel) ReleaseBrowser();
        };
        RegisterPropertyChangedCallback(VisibilityProperty, async (_, _) =>
        {
            if (Visibility == Visibility.Visible) await LoadAsync();
            else ReleaseBrowser();
        });
    }

    private static async void OnAppIdChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        await ((SteamSharingWebPanel)sender).LoadAsync();

    private static async void OnLayoutChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        await ((SteamSharingWebPanel)sender).LoadAsync(force: true);

    private async Task LoadAsync(bool force = false)
    {
        if ((!IsOverlayPanel && !IsLoaded) || Visibility != Visibility.Visible ||
            AppId <= 0 || (!force && _loadingAppId == AppId)) return;
        ReleaseBrowser();
        var generation = _generation;
        var appId = AppId;
        _loadingAppId = appId;
        _authenticationAttempts = 0;
        _ready = false;
        _effectiveAccess = NativeAccount is { } native?SteamSharingNativeRules.Reference(native):AppAccess;
        _appPage = _effectiveAccess is not null;
        _helpRequested = false;
        _pageUri = null;
        _loadStartedAt = Environment.TickCount64;
        if (!IsOverlayPanel) Height = 560;
        else
        {
            PanelSurface.Background = new SolidColorBrush(_appPage ? Microsoft.UI.Colors.Transparent : Windows.UI.Color.FromArgb(255, 20, 20, 20));
            PanelSurface.CornerRadius = new CornerRadius(12);
            Height = _appPage ? Math.Max(240, MaxHeight is > 0 and < 4000 ? MaxHeight : 600) : 240;
            CloseHelpButton.Visibility = Visibility.Visible;
        }
        LoadingText.Text = ReportAccountId is not null ? "Memuat formulir laporan…" : HelpTopic is not null ? "Memuat Kendala Game…" : ShowGuideOnly ? "Memuat panduan game…" : "Memuat akses game...";
        ErrorText.Text = IsReadOnlyPanel ? "Panduan game belum dapat dimuat." : "Panel akses game belum dapat dimuat.";
        LoadingRing.IsActive = true;
        LoadingPanel.Visibility = Visibility.Visible;
        ErrorPanel.Visibility = Visibility.Collapsed;
        var browser = new WebView2
        {
            Opacity = 0,
            DefaultBackgroundColor = IsOverlayPanel ? Microsoft.UI.Colors.Transparent : Windows.UI.Color.FromArgb(255, 8, 8, 8)
        };
        _browser = browser;
        BrowserHost.Children.Add(browser);
        AttachScrollViewer();
        UpdateBrowserHeight();
        _watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _watchdog.Tick += Watchdog_Tick;
        _watchdog.Start();
        try
        {
            var environment = await WebView2EnvironmentHelper.GetAsync();
            if (!IsCurrent(browser, generation)) return;
            await browser.EnsureCoreWebView2Async(environment);
            if (!IsCurrent(browser, generation)) return;
            var core = browser.CoreWebView2;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.BasicAuthenticationRequested += BasicAuthenticationRequested;
            core.NavigationStarting += NavigationStarting;
            core.NavigationCompleted += NavigationCompleted;
            _messageHandler = (sender, args) => { if (IsCurrent(browser, generation)) WebMessageReceived(sender, args); };
            core.WebMessageReceived += _messageHandler;
            core.NewWindowRequested += NewWindowRequested;
            core.ProcessFailed += ProcessFailed;
            if(NativeAccount is { } nativeEntry)
            {
                var service=((App)App.Current).GetRequiredService<INativeSharingPageService>();
                _nativeRequestCts=new CancellationTokenSource();
                var token=_nativeRequestCts.Token;
                // A folder mapping suppresses this event, including API requests. Serve the entire local origin here.
                core.AddWebResourceRequestedFilter(SteamSharingNativeRules.Origin+"/*",CoreWebView2WebResourceContext.All);
                _nativeHandler=(sender,args)=>NativeWebResourceRequested(sender,args,nativeEntry,service,browser,generation,token);
                core.WebResourceRequested+=_nativeHandler;
            }
            if (IsReadOnlyPanel)
            {
                var apiOrigin = _effectiveAccess?.Origin.TrimEnd('/') ?? SteamSharingWebsiteSettings.Origin;
                core.AddWebResourceRequestedFilter($"{apiOrigin}/api/*", CoreWebView2WebResourceContext.All);
                core.WebResourceRequested += GuideWebResourceRequested;
            }
            // v1 owns its UI and lifecycle. Only unconverted cards receive the legacy DOM adapter.
            if (!_appPage)
                await core.AddScriptToExecuteOnDocumentCreatedAsync(SteamSharingWebsiteScripts.CreateEmbed(ShowAccountOnly, ShowGuideOnly, HelpTopic));
            if (!IsCurrent(browser, generation)) return;
            UpdateBrowserHeight();
            _pageUri = _effectiveAccess is { } access ? SteamSharingWebsiteRules.GetAppUri(appId, access, AppPanel)
                : SteamSharingWebsiteRules.GetGameUri(appId);
            ((App)App.Current).GetRequiredService<IAppLogService>().Log("SteamWebsite", $"Panel navigation appId={AppId} applicationV1={_appPage} panel={AppPanel}.");
            core.Navigate(_pageUri.AbsoluteUri);
        }
        catch (Exception ex)
        {
            if (IsCurrent(browser, generation)) ShowError(ex.GetType().Name);
        }
    }

    private bool IsCurrent(WebView2 browser, int generation) =>
        generation == _generation && ReferenceEquals(browser, _browser);

    private async void NativeWebResourceRequested(CoreWebView2 core,CoreWebView2WebResourceRequestedEventArgs args,
        FixEntry account,INativeSharingPageService service,WebView2 browser,int generation,CancellationToken ct)
    {
        var deferral=args.GetDeferral();
        try
        {
            if(args.Request.Method=="POST"&&!SteamSharingNativeRules.IsOrigin(args.Request.Headers.GetHeader("Origin")))
                throw new UnauthorizedAccessException("Local origin required.");
            var body="";
            if(args.Request.Content is { } content)
            {
                if(content.Size>8192)throw new ArgumentException("Request too large.");
                using var reader=new Windows.Storage.Streams.DataReader(content.GetInputStreamAt(0));
                await reader.LoadAsync((uint)content.Size);
                body=reader.ReadString((uint)content.Size);
            }
            var response=await service.HandleAsync(account,args.Request.Uri,args.Request.Method,body,ct);
            if(!IsCurrent(browser,generation)||ct.IsCancellationRequested)return;
            var stream=new Windows.Storage.Streams.InMemoryRandomAccessStream();
            using(var writer=new Windows.Storage.Streams.DataWriter(stream.GetOutputStreamAt(0)))
            {writer.WriteBytes(response.Body);await writer.StoreAsync();writer.DetachStream();}
            stream.Seek(0);
            args.Response=core.Environment.CreateWebResourceResponse(stream,response.Status,response.Status==200?"OK":"Request Failed",
                $"Content-Type: {response.ContentType}\r\nCache-Control: no-store\r\nContent-Length: {response.Body.Length}");
        }
        catch(OperationCanceledException){ }
        catch(Exception ex)
        {
            if(IsCurrent(browser,generation))
            {
                args.Response=core.Environment.CreateWebResourceResponse(new Windows.Storage.Streams.InMemoryRandomAccessStream(),503,"Unavailable","Cache-Control: no-store");
                ((App)App.Current).GetRequiredService<IAppLogService>().Log("SteamWebsite",$"Local account request failed ({ex.GetType().Name}).");
            }
        }
        finally{try{deferral.Complete();}catch(Exception){ }}
    }

    private static void GuideWebResourceRequested(CoreWebView2 sender, CoreWebView2WebResourceRequestedEventArgs args)
    {
        if (args.Request.Method is not ("GET" or "HEAD"))
            args.Response = sender.Environment.CreateWebResourceResponse(new Windows.Storage.Streams.InMemoryRandomAccessStream(),
                405, "Method Not Allowed", "Allow: GET, HEAD");
    }

    private void BasicAuthenticationRequested(CoreWebView2 sender, CoreWebView2BasicAuthenticationRequestedEventArgs args)
    {
        if (!SteamSharingWebsiteRules.IsTrustedOrigin(args.Uri) ||
            !args.Challenge.StartsWith("Basic", StringComparison.OrdinalIgnoreCase) || ++_authenticationAttempts > 3)
        {
            args.Cancel = true;
            ShowError("Authentication");
            return;
        }
        args.Response.UserName = SteamSharingWebsiteSettings.AccessUserName;
        args.Response.Password = SteamSharingWebsiteSettings.AccessPassword;
    }

    private async void NavigationStarting(CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args)
    {
        if (IsExpectedPage(args.Uri)) return;
        args.Cancel = true;
        if (args.IsUserInitiated) await OpenExternalAsync(args.Uri);
    }

    private void NavigationCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
    {
        if (_appPage) ((App)App.Current).GetRequiredService<IAppLogService>().Log("SteamWebsite", $"Application navigation completed appId={AppId} success={args.IsSuccess}.");
        // The initial 401 completes before WebView retries with the supplied Basic credentials.
        if (!args.IsSuccess && args.WebErrorStatus != CoreWebView2WebErrorStatus.ValidAuthenticationCredentialsRequired)
            ShowError(args.WebErrorStatus.ToString());
    }

    private async void NewWindowRequested(CoreWebView2 sender, CoreWebView2NewWindowRequestedEventArgs args)
    {
        args.Handled = true;
        if (args.IsUserInitiated) await OpenExternalAsync(args.Uri);
    }

    private static async Task OpenExternalAsync(string value)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.UserInfo.Length == 0 &&
            uri.Scheme is "https" or "http")
        {
            try { await Launcher.LaunchUriAsync(uri); } catch { }
        }
    }

    private void ProcessFailed(CoreWebView2 sender, CoreWebView2ProcessFailedEventArgs args) => ShowError("BrowserProcess");
    private void Watchdog_Tick(object? sender, object args) { if (!_ready) ShowError("Timeout"); }

    private void WebMessageReceived(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        if (!IsExpectedPage(args.Source)) return;
        try
        {
            using var document = JsonDocument.Parse(args.WebMessageAsJson);
            var message = document.RootElement.Clone();
            var generation = _generation;
            var browser = _browser;
            // Layout changes and report overlays can create/resize WebViews. Run them
            // after the COM callback returns, and discard messages from closed panels.
            DispatcherQueue.TryEnqueue(() =>
            {
                if (browser is not null && IsCurrent(browser, generation))
                    ProcessWebMessage(message);
            });
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException) { }
    }

    private void ProcessWebMessage(JsonElement message)
    {
        try
        {
            if (_appPage)
            {
                if (SteamSharingWebsiteRules.IsAppMessage(message, AppId)) ReceiveAppMessage(message);
                return;
            }
            if (!message.TryGetProperty("appId", out var id) || id.GetInt32() != AppId ||
                !message.TryGetProperty("kind", out var kind)) return;
            switch (kind.GetString())
            {
                case "sharing-ready":
                    if (!_ready)
                    {
                        var layoutApplied = message.TryGetProperty("denuvoLayoutApplied", out var layout) && layout.ValueKind == JsonValueKind.True;
                        ((App)App.Current).GetRequiredService<IAppLogService>().Log("SteamWebsite", $"Panel ready appId={AppId} elapsedMs={Environment.TickCount64 - _loadStartedAt} denuvoLayoutApplied={layoutApplied} guideOnly={ShowGuideOnly} helpPopup={HelpTopic is not null}.");
                    }
                    _ready = true;
                    _watchdog?.Stop();
                    LoadingRing.IsActive = false;
                    LoadingPanel.Visibility = Visibility.Collapsed;
                    ErrorPanel.Visibility = Visibility.Collapsed;
                    if (_browser is not null) _browser.Opacity = 1;
                    if (HelpTopic is not null)
                    {
                        CloseHelpButton.Visibility = Visibility.Collapsed;
                        _browser?.Focus(FocusState.Programmatic);
                    }
                    if (ShowGuideOnly && message.TryGetProperty("helpItems", out var helpItems))
                        HelpTopicsAvailable?.Invoke(ReadHelpTopics(helpItems));
                    DispatcherQueue.TryEnqueue(SendHostScrollState);
                    break;
                case "sharing-scroll":
                    if (message.TryGetProperty("delta", out var delta) && delta.TryGetDouble(out var amount) && double.IsFinite(amount))
                        ScrollHost(amount);
                    break;
                case "sharing-height":
                    if (FitsContent && message.TryGetProperty("height", out var height) && height.TryGetDouble(out var pixels) &&
                        double.IsFinite(pixels) && pixels is >= 1 and <= 16000)
                    {
                        if (!_contentMeasured)
                        {
                            _contentMeasured = true;
                            ((App)App.Current).GetRequiredService<IAppLogService>().Log("SteamWebsite", $"Panel fitted appId={AppId} height={pixels:0} guideOnly={ShowGuideOnly}.");
                        }
                        if (Math.Abs(Height - pixels) >= 1) Height = pixels;
                    }
                    break;
                case "sharing-dialog":
                    if (FitsContent)
                    {
                        _dialogOpen = message.TryGetProperty("open", out var open) && open.ValueKind == JsonValueKind.True;
                        SendHostScrollState();
                    }
                    else if (_scroll is not null)
                    {
                        _scroll.ChangeView(null, _scroll.ScrollableHeight, null, true);
                    }
                    break;
                case "sharing-help-closed":
                    if (HelpTopic is not null) DispatcherQueue.TryEnqueue(() => HelpClosed?.Invoke());
                    break;
                case "sharing-help-size":
                    if (HelpTopic is not null && message.TryGetProperty("height", out var dialogHeight) &&
                        dialogHeight.TryGetInt32(out var requestedHeight))
                    {
                        var targetHeight = Math.Clamp(requestedHeight, 80, 4000);
                        if (Height != targetHeight) Height = targetHeight;
                    }
                    break;
                case "sharing-error":
                    ShowError("PageUnavailable");
                    break;
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException) { }
    }

    private bool IsExpectedPage(string value) => _appPage
        ? _pageUri is not null && _effectiveAccess is { } access &&
            SteamSharingWebsiteRules.IsAppUri(value, AppId, access, AppPanel, allowAccessSelection: true)
        : SteamSharingWebsiteRules.IsGameUri(value, AppId);

    private void ReceiveAppMessage(JsonElement message)
    {
        if (!message.TryGetProperty("kind", out var kind) || kind.ValueKind != JsonValueKind.String) return;
        switch (kind.GetString())
        {
            case "ready":
                if (!message.TryGetProperty("panel", out var panel) || panel.GetString() != AppPanel) return;
                if (HelpTopic is null && !ShowGuideOnly && _effectiveAccess is { } access &&
                    message.TryGetProperty("accessId", out var selected) && selected.ValueKind == JsonValueKind.String &&
                    Guid.TryParseExact(selected.GetString(), "D", out var id))
                {
                    if(access.AccountId is not null&&(!message.TryGetProperty("accountId",out var pinned)||pinned.GetString()!=access.AccountId))
                    {ShowError("AccountMismatch");return;}
                    access.SelectedAccessId = id.ToString("D");
                }
                _ready = true;
                _watchdog?.Stop();
                LoadingRing.IsActive = false;
                LoadingPanel.Visibility = ErrorPanel.Visibility = Visibility.Collapsed;
                if (_browser is not null) _browser.Opacity = 1;
                if (!IsOverlayPanel && message.TryGetProperty("helpItems", out var topics))
                    HelpTopicsAvailable?.Invoke(ReadHelpTopics(topics));
                _lastAppHostState = null;
                SendHostScrollState();
                if (HelpTopic is not null && !_helpRequested)
                {
                    _helpRequested = true;
                    CloseHelpButton.Visibility = Visibility.Collapsed;
                    PostAppMessage("help-request", new { slug = HelpTopic });
                    _browser?.Focus(FocusState.Programmatic);
                }
                if (ReportAccountId is not null && !_helpRequested)
                {
                    _helpRequested = true;
                    CloseHelpButton.Visibility = Visibility.Collapsed;
                    PostAppMessage("report-request", new { accountId = ReportAccountId });
                    _browser?.Focus(FocusState.Programmatic);
                }
                ((App)App.Current).GetRequiredService<IAppLogService>().Log("SteamWebsite", $"Application v1 ready appId={AppId} panel={AppPanel}.");
                break;
            case "size":
                if (FitsContent && message.TryGetProperty("height", out var height) &&
                    height.TryGetDouble(out var pixels) && double.IsFinite(pixels) && pixels is >= 1 and <= 16000)
                {
                    if (!_contentMeasured)
                    {
                        _contentMeasured = true;
                        ((App)App.Current).GetRequiredService<IAppLogService>().Log("SteamWebsite", $"Application v1 fitted appId={AppId} height={pixels:0} panel={AppPanel}.");
                    }
                    if (Math.Abs(Height - pixels) >= 1) Height = pixels;
                    SendHostScrollState();
                }
                break;
            case "scroll-boundary":
                if (_ready && !_dialogOpen && !IsOverlayPanel && message.TryGetProperty("delta", out var delta) &&
                    delta.TryGetDouble(out var amount) && double.IsFinite(amount)) ScrollHost(amount);
                break;
            case "dialog-state":
                if (!message.TryGetProperty("id", out var dialogId) || dialogId.GetString() is not ("desktop-help" or "desktop-report" or "desktop-media")) return;
                _dialogOpen = message.TryGetProperty("open", out var open) && open.ValueKind == JsonValueKind.True;
                SendHostScrollState();
                if (IsOverlayPanel && _helpRequested && dialogId.GetString() == (ReportAccountId is null ? "desktop-help" : "desktop-report") && !_dialogOpen)
                    DispatcherQueue.TryEnqueue(() => HelpClosed?.Invoke());
                break;
            case "dialog-size":
                if (IsOverlayPanel && _helpRequested && message.TryGetProperty("id", out var helpId) &&
                    helpId.GetString() == (ReportAccountId is null ? "desktop-help" : "desktop-report") && message.TryGetProperty("height", out var helpHeight) &&
                    helpHeight.TryGetInt32(out var requested) && requested is >= 80 and <= 4000)
                {
                    var limit = double.IsFinite(MaxHeight) ? Math.Clamp(MaxHeight, 80, 900) : 900;
                    Height = Math.Clamp(requested, 80, limit);
                    SendHostScrollState();
                }
                break;
            case "report-request":
                if (_ready && !IsReadOnlyPanel && !IsOverlayPanel && message.TryGetProperty("accountId",out var reportAccount) &&
                    reportAccount.ValueKind == JsonValueKind.String && Guid.TryParseExact(reportAccount.GetString(),"D",out _))
                    ReportRequested?.Invoke(this,reportAccount.GetString()!);
                break;
            case "error": ShowError("ApplicationPageUnavailable"); break;
        }
    }

    private void PostAppMessage(string kind, object? data = null)
    {
        if (_browser?.CoreWebView2 is not { } core) return;
        var payload = JsonSerializer.SerializeToElement(data ?? new { });
        var message = new Dictionary<string, object?>
        {
            ["protocol"] = "nexaplay-sharing", ["version"] = 1, ["appid"] = AppId, ["kind"] = kind
        };
        foreach (var item in payload.EnumerateObject()) message[item.Name] = item.Value;
        core.PostWebMessageAsJson(JsonSerializer.Serialize(message));
    }

    private static IReadOnlyList<SteamSharingHelpTopic> ReadHelpTopics(JsonElement items)
    {
        var topics = new List<SteamSharingHelpTopic>();
        if (items.ValueKind != JsonValueKind.Array) return topics;
        foreach (var item in items.EnumerateArray().Take(12))
        {
            if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("slug", out var slugValue) ||
                slugValue.ValueKind != JsonValueKind.String || !item.TryGetProperty("title", out var titleValue) ||
                titleValue.ValueKind != JsonValueKind.String) continue;
            var slug = slugValue.GetString()!;
            var title = titleValue.GetString()!.Trim();
            if (IsHelpSlug(slug) && title is { Length: > 0 and <= 160 })
                topics.Add(new(slug, title));
        }
        return topics;
    }

    private static bool IsHelpSlug(string slug) =>
        slug is { Length: > 0 and <= 80 } && slug.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_');

    private void ScrollHost(double amount)
    {
        if (_scroll is null) return;
        var target = Math.Clamp((_animatedScrollOffset ?? _scroll.VerticalOffset) + Math.Clamp(amount, -1200, 1200), 0, _scroll.ScrollableHeight);
        _animatedScrollOffset = FitsContent ? target : null;
        if (!_scroll.ChangeView(null, target, null, disableAnimation: !FitsContent))
            _animatedScrollOffset = null;
    }

    private void AttachScrollViewer()
    {
        for (DependencyObject? parent = this; parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is ScrollViewer viewer)
            {
                _scroll = viewer;
                _scroll.ViewChanged += Scroll_ViewChanged;
                _scroll.SizeChanged += Scroll_SizeChanged;
                break;
            }
        }
    }

    private void Scroll_ViewChanged(object? sender, ScrollViewerViewChangedEventArgs args)
    {
        if (!args.IsIntermediate) _animatedScrollOffset = null;
        UpdateBrowserHeight();
    }
    private void Scroll_SizeChanged(object sender, SizeChangedEventArgs args) => UpdateBrowserHeight();

    private void UpdateBrowserHeight()
    {
        if (IsOverlayPanel) return;
        var available = _scroll?.ViewportHeight ?? XamlRoot?.Size.Height ?? 636;
        if (!FitsContent && available > 0)
        {
            var height = Math.Max(320, Math.Round(available - 76));
            if (Math.Abs(Height - height) > 1) Height = height;
        }
        SendHostScrollState();
    }

    private void SendHostScrollState()
    {
        if (!_ready || _browser?.CoreWebView2 is null) return;
        try
        {
            if (_appPage)
            {
                var y = _scroll is null ? 0 : TransformToVisual(_scroll).TransformPoint(new Windows.Foundation.Point()).Y;
                var viewportHeight = _scroll?.ViewportHeight ?? ActualHeight;
                var top = Math.Clamp(76 - y, 0, Math.Max(0, ActualHeight - 80));
                var visibleHeight = Math.Max(80, Math.Min(ActualHeight, viewportHeight - y) - top);
                var appState = new
                {
                    embedded = true, helpInHost = ShowAccountOnly, helpOnly = HelpTopic is not null,
                    reportInHost = !IsOverlayPanel && !IsReadOnlyPanel, reportOnly = ReportAccountId is not null,
                    scrollMode = FitsContent ? "content" : "document",
                    beforePanel = y > 77, canReturn = _scroll?.VerticalOffset > 1,
                    canContinue = _scroll is not null && _scroll.VerticalOffset < _scroll.ScrollableHeight - 1,
                    viewport = new { top = IsOverlayPanel ? 0 : (int)top, height = IsOverlayPanel ? (int)ActualHeight : (int)visibleHeight }
                };
                var serialized = JsonSerializer.Serialize(appState);
                if (_lastAppHostState != serialized) { _lastAppHostState = serialized; PostAppMessage("host-state", appState); }
                return;
            }
            if (_scroll is null) return;
            var dialogTop = FitsContent && _dialogOpen
                ? (int)Math.Max(22, 82 - TransformToVisual(_scroll).TransformPoint(new Windows.Foundation.Point()).Y)
                : 0;
            var state = (Before: _scroll.VerticalOffset < _scroll.ScrollableHeight - 1, Return: _scroll.VerticalOffset > 1,
                Height: (int)_scroll.ViewportHeight, DialogTop: dialogTop);
            if (_lastHostScroll == state) return;
            _lastHostScroll = state;
            _browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
            {
                kind = "sharing-host-scroll", appId = AppId, beforePanel = state.Before, canReturn = state.Return,
                viewportHeight = state.Height, dialogTop = state.DialogTop
            }));
        }
        catch (Exception) { }
    }

    private void ShowError(string reason)
    {
        _watchdog?.Stop();
        LoadingRing.IsActive = false;
        LoadingPanel.Visibility = Visibility.Collapsed;
        ErrorPanel.Visibility = Visibility.Visible;
        if (IsOverlayPanel)
        {
            Height = 240;
            CloseHelpButton.Visibility = Visibility.Visible;
        }
        if (_browser is not null) _browser.Opacity = 0;
        ((App)App.Current).GetRequiredService<IAppLogService>().Log("SteamWebsite", $"Panel load failed appId={AppId} ({reason}).");
    }

    private async void Retry_Click(object sender, RoutedEventArgs args) => await LoadAsync(force: true);
    private void CloseHelp_Click(object sender, RoutedEventArgs args) => HelpClosed?.Invoke();

    internal Task ShowHelpAsync()
    {
        if (AppAccess is not null) Height = Math.Clamp(double.IsFinite(MaxHeight) ? MaxHeight : 600, 240, 900);
        var loading = LoadAsync();
        CloseHelpButton.Focus(FocusState.Programmatic);
        return loading;
    }

    public void ReleaseBrowser()
    {
        _nativeRequestCts?.Cancel();_nativeRequestCts?.Dispose();_nativeRequestCts=null;
        ++_generation;
        _loadingAppId = 0;
        _ready = false;
        _dialogOpen = false;
        _contentMeasured = false;
        _animatedScrollOffset = null;
        _lastHostScroll = null;
        _lastAppHostState = null;
        LoadingRing.IsActive = false;
        if (_watchdog is not null) { _watchdog.Stop(); _watchdog.Tick -= Watchdog_Tick; _watchdog = null; }
        if (_scroll is not null) { _scroll.ViewChanged -= Scroll_ViewChanged; _scroll.SizeChanged -= Scroll_SizeChanged; _scroll = null; }
        var browser = _browser;
        _browser = null;
        if (browser is null) return;
        try
        {
            if (browser.CoreWebView2 is { } core)
            {
                if (_appPage)
                    core.PostWebMessageAsJson(JsonSerializer.Serialize(new { protocol = "nexaplay-sharing", version = 1, appid = AppId, kind = "dispose" }));
                core.BasicAuthenticationRequested -= BasicAuthenticationRequested;
                core.NavigationStarting -= NavigationStarting;
                core.NavigationCompleted -= NavigationCompleted;
                if (_messageHandler is not null) core.WebMessageReceived -= _messageHandler;
                core.NewWindowRequested -= NewWindowRequested;
                core.ProcessFailed -= ProcessFailed;
                core.WebResourceRequested -= GuideWebResourceRequested;
                if(_nativeHandler is not null)core.WebResourceRequested-=_nativeHandler;
                core.Stop();
            }
            browser.Close();
        }
        catch (Exception) { }
        BrowserHost.Children.Clear();
        _messageHandler = null;
        _nativeHandler = null;
    }
}

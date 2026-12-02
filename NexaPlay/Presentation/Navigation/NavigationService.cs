using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using NexaPlay.Contracts.Navigation;
using NexaPlay.Presentation.Views.Pages;
using System;
using Microsoft.UI.Xaml.Navigation;
using NexaPlay.Contracts.Services;
using NexaPlay.Core.Models;

namespace NexaPlay.Presentation.Navigation;

public sealed class NavigationService : INavigationService
{
    private Frame? _frame;
    private readonly ISteamSharingNoticeService _sharingNotice;

    public NavigationService(ISteamSharingNoticeService sharingNotice) => _sharingNotice = sharingNotice;

    public void Initialize(Frame frame)
    {
        if (_frame is not null) _frame.Navigating -= OnNavigating;
        _frame = frame;
        _frame.Navigating += OnNavigating;
    }

    private void OnNavigating(object sender, NavigatingCancelEventArgs e)
    {
        if (e.SourcePageType == typeof(BypassGamesPage)) return; // The destination resolves its active tab.
        if (e.SourcePageType == typeof(BypassGameDetailPage) &&
            e.Parameter is ValueTuple<int, FixEntry?> payload && payload.Item2?.IsSteamType == true) return;
        _sharingNotice.EndVisit();
    }

    public bool CanGoBack => _frame?.CanGoBack ?? false;

    public bool Navigate<T>(object? parameter = null) where T : Microsoft.UI.Xaml.Controls.Page
        => Navigate(typeof(T), parameter);

    public bool Navigate(Type pageType, object? parameter = null)
    {
        if (_frame is null) return false;
        if (_frame.CurrentSourcePageType == pageType) return true;
        return _frame.Navigate(pageType, parameter, new SlideNavigationTransitionInfo
        {
            Effect = SlideNavigationTransitionEffect.FromRight
        });
    }

    public void GoBack() => _frame?.GoBack();
}

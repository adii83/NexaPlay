using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;

namespace NexaPlay.Presentation.Views.Dialogs;

public sealed partial class SteamSharingRulesDialog : ContentDialog
{
    private readonly bool _readOnly;
    private XamlRoot? _observedRoot;

    public SteamSharingRulesDialog(bool readOnly = false)
    {
        _readOnly = readOnly;
        InitializeComponent();
        if (readOnly)
        {
            AcknowledgementPanel.Visibility = Visibility.Collapsed;
            PrimaryButtonText = string.Empty;
            CloseButtonText = "Tutup";
        }
    }

    public bool HasRead => ReadCheckBox?.IsChecked == true;
    public bool SuppressTwoDays => SuppressCheckBox.IsChecked == true;

    private void OnReadChanged(object sender, RoutedEventArgs e) => IsPrimaryButtonEnabled = HasRead;

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (!_readOnly && !HasRead) args.Cancel = true;
    }

    private void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        _observedRoot = XamlRoot;
        if (_observedRoot is not null) _observedRoot.Changed += OnRootChanged;
        UpdateBounds();
        RulesScroll.Focus(FocusState.Programmatic);
    }

    private void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        if (_observedRoot is not null) _observedRoot.Changed -= OnRootChanged;
        _observedRoot = null;
    }

    private void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => UpdateBounds();

    private void UpdateBounds()
    {
        if (XamlRoot is null) return;
        RulesLayout.Width = Math.Clamp(XamlRoot.Size.Width - 96, 200, 600);
        RulesScroll.MaxHeight = Math.Clamp(XamlRoot.Size.Height - 300, 120, 430);
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;

using CDS.ImageDisplay.Display;
using CDS.ScriptChat.Core;

namespace CDS.ScriptChat.Avalonia;

/// <summary>
/// Shows an attached image at any zoom, and below it everything the model is told about it, as plain
/// text that can be scrolled and selected.
/// </summary>
internal sealed partial class AttachedImageWindow : Window
{
    private readonly CancellationTokenSource _closing = new();

    /// <summary>Initialises a new instance of the <see cref="AttachedImageWindow"/> class.</summary>
    public AttachedImageWindow()
    {
        // The description is content, and a host can have replaced Avalonia's log since the panel
        // last checked it (D33).
        AvaloniaLogFilter.EnsureInstalled();
        InitializeComponent();
    }

    /// <summary>Shows an image. Called once for each window. The picture appears when it has been decoded.</summary>
    /// <param name="image">The image to show.</param>
    public async void ShowImage(ScriptChatImage image)
    {
        ShowDescription(image.Description);

        var isShown = await ImageDecoder.UseAsync(image, CopyToPanel, _closing.Token).ConfigureAwait(true);
        if (_closing.IsCancellationRequested)
        {
            // The copy may have been made just as the window closed.
            _imagePanel.ClearImage();
            return;
        }

        _noPreviewText.IsVisible = !isShown;
    }

    /// <inheritdoc />
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        // So that the keyboard can scroll the description straight away.
        (_descriptionTextBox.IsVisible ? (Control)_descriptionTextBox : _closeButton).Focus();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // Hiding the owner hides this too, without closing it or ever showing it again. Closed a
        // moment later, because the owner is still part way through hiding its windows.
        if (change.Property == IsVisibleProperty && !change.GetNewValue<bool>() && !_closing.IsCancellationRequested)
        {
            Dispatcher.UIThread.Post(Close);
        }
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        // The picture can be 256 MB, which should not wait for the garbage collector.
        _closing.Cancel();
        _imagePanel.ClearImage();
        base.OnClosed(e);
    }

    /// <summary>Called on a worker thread.</summary>
    private bool CopyToPanel(global::Avalonia.Media.Imaging.Bitmap picture)
    {
        if (_closing.IsCancellationRequested) { return false; }

        _imagePanel.SetImage(picture);
        return true;
    }

    private void ShowDescription(string? description)
    {
        _descriptionTextBox.Text = description;
        if (description is not null) { return; }

        _descriptionTextBox.IsVisible = false;
        _splitter.IsVisible = false;
        _splitGrid.RowDefinitions[2].MinHeight = 0;
        _splitGrid.RowDefinitions[2].Height = GridLength.Auto;
    }

    private void OnImageSizeChanged(object? sender, EventArgs e)
    {
        var hasImage = !_imagePanel.ImageSize.IsEmpty;
        _imagePanel.IsVisible = hasImage;
        _fitButton.IsEnabled = hasImage;
        _actualSizeButton.IsEnabled = hasImage;
    }

    /// <summary>
    /// Puts white behind the transparent parts of an image, or a line drawing would be black on the
    /// dark theme's background.
    /// </summary>
    private void OnImagePaintUnder(object? sender, PanelPaintEventArgs e) =>
        e.Context.FillRectangle(Brushes.White, _imagePanel.PaintRect);

    private void OnFitButtonClick(object? sender, RoutedEventArgs e) =>
        _imagePanel.DisplayMode = BitmapDisplayMode.FitToWindowCentred;

    private void OnActualSizeButtonClick(object? sender, RoutedEventArgs e) =>
        _imagePanel.DisplayMode = BitmapDisplayMode.ActualSizeCentred;

    private void OnCloseButtonClick(object? sender, RoutedEventArgs e) => Close();
}

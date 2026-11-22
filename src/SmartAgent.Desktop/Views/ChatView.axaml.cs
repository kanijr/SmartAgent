using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ColorTextBlock.Avalonia;
using SmartAgent.Desktop.ViewModels;

namespace SmartAgent.Desktop.Views;

public partial class ChatView : UserControl
{
  private ChatViewModel? _subscribedViewModel;

  public ChatView()
  {
    InitializeComponent();

    ComposerInput.AddHandler(
        KeyDownEvent,
        ComposerInput_KeyDown,
        RoutingStrategies.Tunnel);

    DataContextChanged += (_, _) =>
    {
      DetachItems();
      AttachItems();
    };

    AttachedToVisualTree += (_, _) => AttachItems();
    DetachedFromVisualTree += (_, _) => DetachItems();
  }
  private void OnMdAttached(object? sender, VisualTreeAttachmentEventArgs e)
  {
    if (sender is not Control md)
      return;

    md.PropertyChanged -= OnMdPropertyChanged;
    md.PropertyChanged += OnMdPropertyChanged;

    SchedulePatch(md);
  }

  private void OnMdPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
  {
    if (sender is Control md && e.Property.Name == "Markdown")
      SchedulePatch(md);
  }

  private void SchedulePatch(Control md)
  {
    Dispatcher.UIThread.Post(() => PatchInline(md), DispatcherPriority.Loaded);

    DispatcherTimer.RunOnce(() => PatchInline(md), TimeSpan.FromMilliseconds(150));
  }

  private void PatchInline(Control md)
  {
    var fg = FindBrush("InlineCodeForeground");
    var bg = FindBrush("InlineCodeBackground");

    foreach (var tb in md.GetVisualDescendants().OfType<CTextBlock>())
    {
      foreach (var code in tb.Content.OfType<CCode>())
      {
        if (fg is not null && code.Foreground != fg)
          code.SetCurrentValue(CInline.ForegroundProperty, fg);
        if (bg is not null && code.Background != bg)
          code.SetCurrentValue(CInline.BackgroundProperty, bg);
      }
    }
  }

  private IBrush? FindBrush(string key) =>
      this.TryFindResource(key, ActualThemeVariant, out var value)
          ? value as IBrush
          : null;

  private void AttachItems()
  {
    if (_subscribedViewModel is not null)
      return;

    _subscribedViewModel = DataContext as ChatViewModel;

    if (_subscribedViewModel is null)
      return;

    _subscribedViewModel.Items.CollectionChanged +=
        OnItemsChanged;

    Dispatcher.UIThread.Post(
        () => MessagesScroll.ScrollToEnd(),
        DispatcherPriority.Loaded);
  }

  private void DetachItems()
  {
    if (_subscribedViewModel is not null)
    {
      _subscribedViewModel.Items.CollectionChanged -=
          OnItemsChanged;
    }

    _subscribedViewModel = null;
  }

  private void OnItemsChanged(
      object? sender,
      NotifyCollectionChangedEventArgs e)
  {
    Dispatcher.UIThread.Post(
        () => MessagesScroll.ScrollToEnd(),
        DispatcherPriority.Loaded);
  }

  private async void SelectFolder_Click(
      object? sender,
      RoutedEventArgs e)
  {
    if (DataContext is not ChatViewModel vm ||
        !vm.CanChangeDirectory)
    {
      return;
    }

    var topLevel = TopLevel.GetTopLevel(this);

    if (topLevel is null)
      return;

    var folders =
        await topLevel.StorageProvider.OpenFolderPickerAsync(
            new FolderPickerOpenOptions
            {
              Title = "Виберіть робочий каталог",
              AllowMultiple = false
            });

    if (folders.Count == 0)
      return;

    string? path = folders[0].TryGetLocalPath();

    if (!string.IsNullOrWhiteSpace(path))
      vm.SetWorkingDirectory(path);
  }

  private void ComposerInput_KeyDown(
      object? sender,
      KeyEventArgs e)
  {
    if (e.Key != Key.Enter ||
        e.KeyModifiers.HasFlag(KeyModifiers.Shift))
    {
      return;
    }

    if (DataContext is not ChatViewModel vm)
      return;

    e.Handled = true;

    if (vm.SendCommand.CanExecute(null))
      vm.SendCommand.Execute(null);
  }
}
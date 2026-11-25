using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using SmartAgent.Core.History;
using SmartAgent.Desktop.ViewModels;

namespace SmartAgent.Desktop.Views;

public partial class MainWindow : Window
{
  private AgentSessionSummary? _pendingDelete;

  public MainWindow()
  {
    InitializeComponent();
  }

  private void DeleteSession_Click(object? sender, RoutedEventArgs e)
  {
    e.Handled = true;

    if (sender is not Button { Tag: AgentSessionSummary session } ||
        DataContext is not MainWindowViewModel { CanNavigate: true })
    {
      return;
    }

    _pendingDelete = session;
    DeleteTitleText.Text = session.Title;
    DeleteOverlay.IsVisible = true;
    CancelDeleteButton.Focus();
  }

  private void CancelDelete_Click(object? sender, RoutedEventArgs e)
      => CloseDeleteOverlay();

  private async void ConfirmDelete_Click(object? sender, RoutedEventArgs e)
  {
    var session = _pendingDelete;
    CloseDeleteOverlay();

    if (session is null || DataContext is not MainWindowViewModel vm)
      return;

    try
    {
      await vm.DeleteSessionAsync(session);
    }
    catch (Exception ex)
    {
      vm.Chat.StatusText = $"Не вдалося видалити чат: {ex.Message}";
    }
  }

  // Клік по затемненому фону поза карткою = скасування
  private void DeleteOverlay_PointerPressed(object? sender, PointerPressedEventArgs e)
  {
    if (e.Source == DeleteOverlay)
      CloseDeleteOverlay();
  }

  // Esc = скасування
  protected override void OnKeyDown(KeyEventArgs e)
  {
    if (e.Key == Key.Escape && DeleteOverlay.IsVisible)
    {
      CloseDeleteOverlay();
      e.Handled = true;
      return;
    }

    base.OnKeyDown(e);
  }

  private void CloseDeleteOverlay()
  {
    DeleteOverlay.IsVisible = false;
    _pendingDelete = null;
  }
}

using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartAgent.Core.History;
using SmartAgent.Core.Interfaces;

namespace SmartAgent.Desktop.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
  private readonly IAgentSessionService _sessionService;

  public ChatViewModel Chat { get; }
  public SettingsViewModel Settings { get; }

  public ObservableCollection<AgentSessionSummary> Sessions
  { get; } = new();

  [ObservableProperty]
  [NotifyPropertyChangedFor(nameof(IsSettingsOpen))]
  private object currentPage;

  public bool IsSettingsOpen => CurrentPage == Settings;

  [ObservableProperty]
  private AgentSessionSummary? selectedSession;

  public bool CanNavigate => !Chat.IsRunning;

  public MainWindowViewModel(
      IAgentSessionService sessionService,
      ChatViewModel chat,
      SettingsViewModel settings)
  {
    _sessionService = sessionService;
    Chat = chat;
    Settings = settings;

    currentPage = Chat;

    Chat.RunFinished = OnRunFinishedAsync;

    Chat.PropertyChanged += (_, e) =>
    {
      if (e.PropertyName == nameof(Chat.IsRunning))
      {
        OnPropertyChanged(nameof(CanNavigate));
        NewChatCommand.NotifyCanExecuteChanged();
        OpenSettingsCommand.NotifyCanExecuteChanged();
      }
    };
  }

  public async Task InitializeAsync()
  {
    await RefreshInternalAsync(
        preferredSessionId: null,
        selectMostRecent: false);
  }

  partial void OnSelectedSessionChanged(
      AgentSessionSummary? value)
  {
    if (value is not null)
      _ = LoadSelectedSessionAsync(value);
  }

  private async Task LoadSelectedSessionAsync(
      AgentSessionSummary session)
  {
    try
    {
      await Chat.LoadSessionAsync(
          session.Id,
          session.Title,
          session.WorkingDirectory);
    }
    catch (Exception ex)
    {
      Chat.StatusText = $"Не вдалося відкрити сесію: {ex.Message}";
    }
  }

  private async Task RefreshInternalAsync(
      Guid? preferredSessionId,
      bool selectMostRecent)
  {
    var sessions = await _sessionService.GetSessionsAsync();

    Guid? desiredId =
        preferredSessionId ?? SelectedSession?.Id;

    if (desiredId is null &&
        selectMostRecent &&
        sessions.Count > 0)
    {
      desiredId = sessions[0].Id;
    }

    Sessions.Clear();

    foreach (var session in sessions)
      Sessions.Add(session);

    SelectedSession = Sessions.FirstOrDefault(
        s => s.Id == desiredId);
  }

  [RelayCommand]
  private async Task RefreshSessionsAsync()
  {
    try
    {
      await RefreshInternalAsync(
          SelectedSession?.Id,
          selectMostRecent: false);
    }
    catch (Exception ex)
    {
      Chat.StatusText = $"Не вдалося оновити сесії: {ex.Message}";
    }
  }

  private async Task OnRunFinishedAsync(Guid? sessionId)
  {
    try
    {
      await RefreshInternalAsync(
          sessionId,
          selectMostRecent: sessionId is null);
    }
    catch (Exception ex)
    {
      Chat.StatusText = $"Не вдалося оновити історію: {ex.Message}";
    }
  }

  private bool CanChangePage() => CanNavigate;

  [RelayCommand(CanExecute = nameof(CanChangePage))]
  private void NewChat()
  {
    SelectedSession = null;
    Chat.NewChat();
    CurrentPage = Chat;
  }

  [RelayCommand(CanExecute = nameof(CanChangePage))]
  private async Task OpenSettingsAsync()
  {
    await Settings.LoadAsync();
    CurrentPage = Settings;
  }

  [RelayCommand]
  private void BackToChat()
  {
    CurrentPage = Chat;
  }


  public async Task DeleteSessionAsync(AgentSessionSummary session)
  {
    if (!CanNavigate)
      return;

    await _sessionService.DeleteSessionAsync(session.Id);

    bool wasSelected = SelectedSession?.Id == session.Id;

    if (wasSelected)
    {
      SelectedSession = null;
      Chat.NewChat();
    }

    await RefreshInternalAsync(
        preferredSessionId: wasSelected
            ? null
            : SelectedSession?.Id,
        selectMostRecent: false);
  }
}

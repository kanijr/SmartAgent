
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartAgent.Core.Interfaces;
using SmartAgent.Core.Llm;

namespace SmartAgent.Desktop.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
  private readonly ILlmSettingsStore _settingsStore;
  private readonly IApiKeyVault _vault;

  private LlmSettings? _savedSettings;

  public ObservableCollection<ILlmProvider> Providers
  { get; } = new();

  public ObservableCollection<ModelInfo> Models
  { get; } = new();

  [ObservableProperty]
  private ILlmProvider? selectedProvider;

  [ObservableProperty]
  private ModelInfo? selectedModel;

  [ObservableProperty]
  private string apiKeyInput = "";

  [ObservableProperty]
  private string riskModelName = "";

  [ObservableProperty]
  private string keyStatus = "Ключ не налаштовано";

  [ObservableProperty]
  private string statusText = "";

  [ObservableProperty]
  private bool isSaving;

  public SettingsViewModel(
      ILlmSettingsStore settingsStore,
      IApiKeyVault vault,
      IEnumerable<ILlmProvider> providers)
  {
    _settingsStore = settingsStore;
    _vault = vault;

    foreach (var provider in providers)
      Providers.Add(provider);
  }

  partial void OnSelectedProviderChanged(ILlmProvider? value)
  {
    Models.Clear();

    if (value is not null)
    {
      foreach (var model in value.Models)
        Models.Add(model);
    }

    SelectedModel = Models.FirstOrDefault();
  }

  partial void OnSelectedModelChanged(ModelInfo? value)
  {
    if (value is null)
    {
      RiskModelName = "";
      return;
    }

    RiskModelName =
        SelectedProvider?.Models
            .FirstOrDefault(m => m.Id == value.RiskModelId)
            ?.DisplayName
        ?? value.RiskModelId;
  }

  public async Task LoadAsync()
  {
    try
    {
      _savedSettings =
          await _settingsStore.LoadAsync();

      ApiKeyInput = "";

      SelectedProvider = Providers.FirstOrDefault(
          p => p.Id == _savedSettings?.ProviderId)
          ?? Providers.FirstOrDefault();

      SelectedModel = Models.FirstOrDefault(
          m => m.Id == _savedSettings?.ModelId)
          ?? Models.LastOrDefault();

      KeyStatus = _savedSettings is null
          ? "API-ключ ще не налаштовано"
          : "Є збережені реквізити API-ключа";

      StatusText = "";
    }
    catch (Exception ex)
    {
      StatusText = $"Не вдалося завантажити налаштування: {ex.Message}";
    }
  }

  [RelayCommand]
  private async Task SaveAsync()
  {
    if (IsSaving)
      return;

    if (SelectedProvider is null ||
        SelectedModel is null)
    {
      StatusText = "Вибери провайдера та модель.";
      return;
    }

    bool providerChanged = _savedSettings is not null &&
          _savedSettings.ProviderId != SelectedProvider.Id;

    string newKey = ApiKeyInput;

    if ((_savedSettings is null || providerChanged) &&
        string.IsNullOrWhiteSpace(newKey))
    {
      StatusText = providerChanged
          ? "Для нового провайдера потрібно ввести API-ключ."
          : "Потрібно ввести API-ключ.";
      return;
    }

    IsSaving = true;

    string? createdCredentialId = null;

    try
    {
      string credentialId;

      if (!string.IsNullOrWhiteSpace(newKey))
      {
        credentialId = Guid.NewGuid().ToString("N");

        await _vault.SaveAsync(
            credentialId, newKey);

        createdCredentialId = credentialId;
      }
      else
      {
        credentialId = _savedSettings!.CredentialId;
      }

      var settings = new LlmSettings(
          SelectedProvider.Id,
          SelectedModel.Id,
          credentialId);

      await _settingsStore.SaveAsync(settings);

      if (_savedSettings is not null &&
        !string.Equals(_savedSettings.CredentialId, credentialId, StringComparison.OrdinalIgnoreCase))
      {
        try
        {
          await _vault.DeleteAsync(_savedSettings.CredentialId);
        }
        catch
        {
        }
        KeyStatus = "API-ключ налаштовано";
      }

      _savedSettings = settings;

      ApiKeyInput = "";
      StatusText = "Налаштування успішно збережено.";
    }
    catch (Exception ex)
    {
      if (createdCredentialId is not null)
      {
        try
        {
          await _vault.DeleteAsync(createdCredentialId);
        }
        catch
        {
          // Початкову помилку не приховуємо.
        }
      }

      StatusText = $"Не вдалося зберегти налаштування: {ex.Message}";
    }
    finally
    {
      IsSaving = false;
    }
  }
}

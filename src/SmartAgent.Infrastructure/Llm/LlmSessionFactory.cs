
using SmartAgent.Core.Interfaces;
using SmartAgent.Core.Llm;

namespace SmartAgent.Infrastructure.Llm;

public sealed class LlmSessionFactory : ILlmSessionFactory
{
  private readonly ILlmSettingsStore _settingsStore;
  private readonly IApiKeyVault _vault;
  private readonly IReadOnlyDictionary<string, ILlmProvider> _providers;
  private (LlmSettings Key, LlmSession Value)? _cache;

  public LlmSessionFactory(ILlmSettingsStore settingsStore, IApiKeyVault vault, IEnumerable<ILlmProvider> providers)
  {
    _settingsStore = settingsStore;
    _vault = vault;
    _providers = providers.ToDictionary(p => p.Id);
  }

  public async Task<LlmSession> CreateAsync(
    CancellationToken cancellationToken = default)
  {
    var settings = await _settingsStore.LoadAsync(cancellationToken);

    if (settings is null)
      throw new InvalidOperationException(
          "LLM не налаштовано. Спочатку вибери моделі та API-ключ.");

    if (_cache is { } c && c.Key == settings)
      return c.Value;

    string? agentKey = await _vault.ReadAsync(
            settings.CredentialId,
            cancellationToken);

    if (string.IsNullOrWhiteSpace(agentKey))
      throw new InvalidOperationException("Не вдалося отримати API-ключ моделі.");

    if (!_providers.TryGetValue(settings.ProviderId, out var provider))
      throw new InvalidOperationException($"Невідомий провайдер: {settings.ProviderId}");

    var model = provider.Models.FirstOrDefault(m => m.Id == settings.ModelId)
      ?? throw new InvalidOperationException($"Невідома модель: {settings.ModelId}");

    var session = new LlmSession(
      provider.CreateClient(model, agentKey),
      provider.CreateRiskAnalyzer(model, agentKey),
      settings
      );

    _cache = (settings, session);

    return session;
  }
}
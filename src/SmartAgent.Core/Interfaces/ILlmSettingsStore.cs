
using SmartAgent.Core.Llm;

namespace SmartAgent.Core.Interfaces;

public interface ILlmSettingsStore
{
  Task<LlmSettings?> LoadAsync(
      CancellationToken cancellationToken = default);

  Task SaveAsync(
      LlmSettings settings,
      CancellationToken cancellationToken = default);
}

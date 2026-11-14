using SmartAgent.Core.Llm;

namespace SmartAgent.Core.Interfaces;

public interface ILlmSessionFactory
{
  Task<LlmSession> CreateAsync(
    CancellationToken cancellationToken = default);
}
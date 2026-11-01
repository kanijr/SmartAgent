
using SmartAgent.Core.Agent;

namespace SmartAgent.Core.Interfaces;

public interface ILlmClient
{
  Task<AgentDecision> GetNextActionAsync(
      AgentRequest request,
      CancellationToken cancellationToken = default);
}

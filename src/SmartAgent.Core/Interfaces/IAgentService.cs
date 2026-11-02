
using SmartAgent.Core.Agent;

namespace SmartAgent.Core.Interfaces;

public interface IAgentService
{
  Task<AgentRunResult> RunAsync(
      AgentRequest request,
      IAgentInteraction interaction,
      CancellationToken cancellationToken = default);
}

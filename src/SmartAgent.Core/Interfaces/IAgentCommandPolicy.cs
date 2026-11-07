
using SmartAgent.Core.Execution;
using SmartAgent.Core.Security;

namespace SmartAgent.Core.Interfaces;

public interface IAgentCommandPolicy
{
  CommandReview Evaluate(ShellCommand command);
}

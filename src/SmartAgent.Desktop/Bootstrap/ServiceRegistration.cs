
using Microsoft.Extensions.DependencyInjection;
using SmartAgent.Core.Interfaces;
using SmartAgent.Desktop.ViewModels;
using SmartAgent.Infrastructure.Shell;
using SmartAgent.Infrastructure.Llm;
using SmartAgent.Core.Services;
using SmartAgent.Core.Security;
using SmartAgent.Infrastructure.Tools;
using SmartAgent.Infrastructure.Persistence;

namespace SmartAgent.Desktop.Bootstrap;

public static class ServiceRegistration
{
  public static IServiceCollection AddSmartAgent(
      this IServiceCollection services)
  {
    services.AddSingleton<ICommandExecutor, ProcessCommandExecutor>();

    services.AddSingleton<ILlmClient, OpenAiLlmClient>();

    services.AddSingleton<IAgentRiskAnalyzer, OpenAiRiskAnalyzer>();

    services.AddSingleton<IAgentCommandPolicy, DefaultAgentCommandPolicy>();

    services.AddSingleton<IReadOnlyToolExecutor, ReadOnlyToolExecutor>();

    services.AddSingleton<IAgentHistoryStore, SqliteAgentHistoryStore>();
    services.AddSingleton<AgentRunner>();
    services.AddSingleton<IAgentService, PersistedAgentService>();

    services.AddSingleton<IAgentSessionService, AgentSessionService>();

    services.AddSingleton<MainWindowViewModel>();

    return services;
  }
}

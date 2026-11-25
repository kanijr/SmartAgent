
using Microsoft.Extensions.DependencyInjection;
using SmartAgent.Core.Interfaces;
using SmartAgent.Desktop.ViewModels;
using SmartAgent.Infrastructure.Shell;
using SmartAgent.Core.Services;
using SmartAgent.Core.Security;
using SmartAgent.Infrastructure.Tools;
using SmartAgent.Infrastructure.Persistence;
using SmartAgent.Infrastructure.Security;
using SmartAgent.Infrastructure.Llm;
using SmartAgent.Infrastructure.Llm.OpenAi;
using SmartAgent.Infrastructure.Llm.Anthropic;

namespace SmartAgent.Desktop.Bootstrap;

public static class ServiceRegistration
{
  public static IServiceCollection AddSmartAgent(
      this IServiceCollection services)
  {
    services.AddSingleton<ICommandExecutor, ProcessCommandExecutor>();
    services.AddSingleton<IAgentCommandPolicy, DefaultAgentCommandPolicy>();
    services.AddSingleton<IReadOnlyToolExecutor, ReadOnlyToolExecutor>();
    services.AddSingleton<IFileWriteExecutor, FileWriteExecutor>();

    services.AddSingleton<ILlmProvider, OpenAiProvider>();
    services.AddSingleton<ILlmProvider, AnthropicProvider>();
    services.AddSingleton<ILlmSessionFactory, LlmSessionFactory>();
    services.AddSingleton<ILlmSettingsStore, SqliteLlmSettingsStore>();
    services.AddSingleton<IApiKeyVault>(_ => ApiKeyVaultFactory.Create());

    services.AddSingleton<AgentRunner>();
    services.AddSingleton<IAgentHistoryStore, SqliteAgentHistoryStore>();
    services.AddSingleton<IAgentService, PersistedAgentService>();
    services.AddSingleton<IAgentSessionService, AgentSessionService>();

    services.AddSingleton<ChatViewModel>();
    services.AddSingleton<SettingsViewModel>();
    services.AddSingleton<MainWindowViewModel>();

    return services;
  }
}

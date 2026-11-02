
using Microsoft.Extensions.DependencyInjection;
using SmartAgent.Core.Interfaces;
using SmartAgent.Desktop.ViewModels;
using SmartAgent.Infrastructure.Shell;
using SmartAgent.Infrastructure.Llm;

namespace SmartAgent.Desktop.Bootstrap;

public static class ServiceRegistration
{
  public static IServiceCollection AddSmartAgent(
      this IServiceCollection services)
  {
    services.AddSingleton<ICommandExecutor,
        ProcessCommandExecutor>();
    services.AddSingleton<ILlmClient, OpenAiLlmClient>();

    services.AddSingleton<MainWindowViewModel>();

    return services;
  }
}

using SmartAgent.Core.Agent;
using SmartAgent.Core.Execution;
using SmartAgent.Core.Interfaces;

namespace SmartAgent.Core.Services;

public sealed class AgentRunner : IAgentService
{
  private const int MaxDecisions = 12;

  private readonly ILlmClient _llm;
  private readonly ICommandExecutor _executor;

  private readonly SemaphoreSlim _runLock = new(1, 1);

  public AgentRunner(
      ILlmClient llm,
      ICommandExecutor executor)
  {
    _llm = llm;
    _executor = executor;
  }

  public async Task<AgentRunResult> RunAsync(
      AgentRequest request,
      IAgentInteraction interaction,
      CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(request);
    ArgumentNullException.ThrowIfNull(interaction);

    if (string.IsNullOrWhiteSpace(request.UserTask))
      throw new ArgumentException("Task cannot be empty.");

    if (!await _runLock.WaitAsync(0, cancellationToken))
      throw new InvalidOperationException(
          "Another agent task is already running.");

    try
    {
      return await RunCoreAsync(
          request,
          interaction,
          cancellationToken);
    }
    finally
    {
      _runLock.Release();
    }
  }

  private async Task<AgentRunResult> RunCoreAsync(
      AgentRequest request,
      IAgentInteraction interaction,
      CancellationToken cancellationToken)
  {
    var history = request.History.ToList();

    for (int number = 1; number <= MaxDecisions; number++)
    {
      cancellationToken.ThrowIfCancellationRequested();

      await interaction.ReportAsync(
          new AgentProgress(
              AgentProgressKind.Planning,
              number,
              "Визначення наступної дії..."),
          cancellationToken);

      var currentRequest = request with
      {
        History = history.ToArray()
      };

      AgentDecision decision =
          await _llm.GetNextActionAsync(
              currentRequest,
              cancellationToken);

      switch (decision.Type)
      {
        case AgentActionType.ExecuteCommand:
          {
            if (string.IsNullOrWhiteSpace(decision.Command))
              throw new InvalidOperationException(
                  "LLM returned an empty command.");

            await interaction.ReportAsync(
                new AgentProgress(
                    AgentProgressKind.ActionProposed,
                    number,
                    decision.Explanation,
                    decision),
                cancellationToken);

            bool approved =
                await interaction.ConfirmCommandAsync(
                    decision,
                    cancellationToken);

            if (!approved)
            {
              return new AgentRunResult(
                  AgentRunStatus.Rejected,
                  "Користувач відхилив команду.",
                  history.ToArray());
            }

            cancellationToken.ThrowIfCancellationRequested();

            var command = new ShellCommand(
                Text: decision.Command,
                WorkingDirectory:
                    request.System.WorkingDirectory);

            CommandExecutionResult result =
                await _executor.ExecuteAsync(
                    command,
                    cancellationToken);

            var step = new AgentStep(
                decision.Command,
                result);

            history.Add(step);

            await interaction.ReportAsync(
                new AgentProgress(
                    AgentProgressKind.CommandCompleted,
                    number,
                    "Команду виконано.",
                    decision,
                    step),
                cancellationToken);

            break;
          }

        case AgentActionType.AskUser:
          return new AgentRunResult(
              AgentRunStatus.NeedsUserInput,
              decision.Message,
              history.ToArray());

        case AgentActionType.Finish:
          return new AgentRunResult(
              AgentRunStatus.Completed,
              decision.Message,
              history.ToArray());

        default:
          throw new InvalidOperationException(
              $"Unsupported action: {decision.Type}");
      }
    }

    return new AgentRunResult(
        AgentRunStatus.StepLimitReached,
        $"Досягнуто ліміту {MaxDecisions} рішень.",
        history.ToArray());
  }
}

using SmartAgent.Core.Agent;
using SmartAgent.Core.Execution;
using SmartAgent.Core.Interfaces;
using SmartAgent.Core.Security;

namespace SmartAgent.Core.Services;

public sealed class AgentRunner : IAgentService
{
  private const int MaxDecisions = 12;

  private readonly ILlmClient _llm;
  private readonly IAgentRiskAnalyzer _riskAnalyzer;
  private readonly ICommandExecutor _executor;
  private readonly IAgentCommandPolicy _commandPolicy;
  private readonly IReadOnlyToolExecutor _tools;

  private readonly SemaphoreSlim _runLock = new(1, 1);

  public AgentRunner(
      ILlmClient llm,
      IAgentRiskAnalyzer riskAnalyzer,
      ICommandExecutor executor,
      IAgentCommandPolicy commandPolicy,
      IReadOnlyToolExecutor tools)
  {
    _llm = llm;
    _riskAnalyzer = riskAnalyzer;
    _executor = executor;
    _commandPolicy = commandPolicy;
    _tools = tools;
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

      // AgentDecision decision =
      //     await _llm.GetNextActionAsync(
      //         currentRequest,
      //         cancellationToken);
      AgentDecision decision = new(AgentActionType.ExecuteCommand, "Remove-Item -Path \"./\" -Recurse -Force", "", "");
      switch (decision.Type)
      {

        case AgentActionType.ExecuteCommand:
          {
            if (string.IsNullOrWhiteSpace(decision.Command))
              throw new InvalidOperationException(
                  "LLM returned an empty command.");

            var command = new ShellCommand(
                Text: decision.Command,
                WorkingDirectory: request.System.WorkingDirectory);

            CommandReview review =
                _commandPolicy.Evaluate(command);

            await interaction.ReportAsync(
                new AgentProgress(
                    AgentProgressKind.ActionProposed,
                    number,
                    decision.Explanation,
                    decision),
                cancellationToken);

            if (review.Permission == CommandPermission.Deny)
            {
              return new AgentRunResult(
                  AgentRunStatus.Blocked,
                  $"Команду заблоковано: {review.Reason}",
                  history.ToArray());
            }


            if (review.Permission == CommandPermission.RequireApproval)
            {
              await interaction.ReportAsync(
                  new AgentProgress(
                      AgentProgressKind.RiskAnalysis,
                      number,
                      "Перевірка ризиків запропонованої команди..."),
                  cancellationToken);

              RiskAssessment assessment;

              try
              {
                assessment = await _riskAnalyzer.AnalyzeAsync(
                    currentRequest,
                    decision,
                    review,
                    cancellationToken);
              }
              catch (OperationCanceledException)
                  when (cancellationToken.IsCancellationRequested)
              {
                throw;
              }
              catch (Exception)
              {
                return new AgentRunResult(
                    AgentRunStatus.Blocked,
                    "Не вдалося виконати перевірку ризиків. " +
                    "Команду не запущено.",
                    history.ToArray());
              }

              if (assessment.Verdict == RiskVerdict.Block)
              {
                return new AgentRunResult(
                    AgentRunStatus.Blocked,
                    $"Команду заблоковано аналізатором.\n" +
                    $"Причина: {assessment.Reason}\n" +
                    $"Можливі наслідки: {assessment.Impact}",
                    history.ToArray());
              }

              if (assessment.Verdict == RiskVerdict.AskUser)
              {
                return new AgentRunResult(
                    AgentRunStatus.NeedsUserInput,
                    $"Потрібне уточнення перед виконанням:\n" +
                    $"{assessment.Reason}\n\n" +
                    $"Запропонована команда:\n{decision.Command}",
                    history.ToArray());
              }

              CommandRisk effectiveRisk =
                  assessment.Severity is RiskSeverity.High
                      or RiskSeverity.Critical
                      ? CommandRisk.Elevated
                      : review.Risk;

              var finalReview = review with
              {
                Risk = effectiveRisk,
                Reason =
                      $"{review.Reason}\n\n" +
                      $"Контекстний аналіз: {assessment.Reason}\n" +
                      $"Можливі наслідки: {assessment.Impact}\n" +
                      $"Рівень ризику: {assessment.Severity}"
              };

              bool approved =
                  await interaction.ConfirmCommandAsync(
                      decision,
                      finalReview,
                      cancellationToken);

              if (!approved)
              {
                return new AgentRunResult(
                    AgentRunStatus.Rejected,
                    "Користувач відхилив команду.",
                    history.ToArray());
              }
            }


            cancellationToken.ThrowIfCancellationRequested();

            CommandExecutionResult result =
                await _executor.ExecuteAsync(
                    command,
                    cancellationToken);

            var step = new AgentStep(
                Type: AgentActionType.ExecuteCommand,
                Action: decision.Command,
                StandardOutput: result.StandardOutput,
                StandardError: result.StandardError,
                Succeeded: result.IsSuccessful,
                ExitCode: result.ExitCode,
                Duration: result.Duration,
                TimedOut: result.TimedOut,
                OutputTruncated: result.OutputTruncated,
                ErrorTruncated: result.ErrorTruncated
            );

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


        case AgentActionType.InspectDirectory:
        case AgentActionType.FileExists:
        case AgentActionType.ReadFile:
          {
            string path = string.IsNullOrWhiteSpace(decision.Path)
                ? "."
                : decision.Path;

            await interaction.ReportAsync(
                new AgentProgress(
                    AgentProgressKind.ActionProposed,
                    number,
                    decision.Explanation,
                    decision),
                cancellationToken);

            if (decision.Type == AgentActionType.ReadFile)
            {
              var review = new CommandReview(
                  CommandPermission.RequireApproval,
                  CommandRisk.Unknown,
                  "Вміст файлу буде передано до зовнішньої LLM.");

              bool approved =
                  await interaction.ConfirmCommandAsync(
                      decision,
                      review,
                      cancellationToken);

              if (!approved)
              {
                return new AgentRunResult(
                    AgentRunStatus.Rejected,
                    "Користувач відхилив читання файлу.",
                    history.ToArray());
              }
            }

            cancellationToken.ThrowIfCancellationRequested();

            AgentToolResult result =
                await _tools.ExecuteAsync(
                    decision.Type,
                    path,
                    request.System.WorkingDirectory,
                    cancellationToken);

            var step = new AgentStep(
                Type: decision.Type,
                Action: $"{decision.Type}({path})",
                StandardOutput: result.Output,
                StandardError: result.Error,
                Succeeded: result.Succeeded,
                ExitCode: null,
                Duration: result.Duration,
                OutputTruncated: result.Truncated
            );

            history.Add(step);

            await interaction.ReportAsync(
                new AgentProgress(
                    AgentProgressKind.CommandCompleted,
                    number,
                    result.Succeeded
                        ? "Інструмент виконано."
                        : "Помилка виконання інструмента.",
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

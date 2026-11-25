using SmartAgent.Core.Agent;
using SmartAgent.Core.Execution;
using SmartAgent.Core.Interfaces;
using SmartAgent.Core.Security;

namespace SmartAgent.Core.Services;

public sealed class AgentRunner : IAgentService
{
  private const int MaxDecisions = 50;
  private readonly ILlmSessionFactory _llmFactory;
  private readonly ICommandExecutor _executor;
  private readonly IAgentCommandPolicy _commandPolicy;
  private readonly IReadOnlyToolExecutor _tools;
  private readonly IFileWriteExecutor _fileWriter;

  private readonly SemaphoreSlim _runLock = new(1, 1);

  public AgentRunner(
      ILlmSessionFactory llmFactory,
      ICommandExecutor executor,
      IAgentCommandPolicy commandPolicy,
      IReadOnlyToolExecutor tools,
      IFileWriteExecutor fileWriter)
  {
    _llmFactory = llmFactory;
    _executor = executor;
    _commandPolicy = commandPolicy;
    _tools = tools;
    _fileWriter = fileWriter;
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
    var llm = await _llmFactory.CreateAsync(cancellationToken);
    var history = request.History.ToList();
    int previousStepsCount = history.Count;
    string taskState = "";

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
        History = history.ToArray(),
        CurrentRunSteps = history.Count - previousStepsCount,
        TaskState = taskState
      };

      AgentDecision decision =
          await llm.Llm.GetNextActionAsync(
              currentRequest,
              cancellationToken);

      if (!string.IsNullOrWhiteSpace(decision.TaskState))
      {
        taskState = decision.TaskState.Trim();

        if (taskState.Length > 2500)
          taskState = taskState[..2500];
      }

      switch (decision.Type)
      {

        case AgentActionType.ExecuteCommand:
        case AgentActionType.WriteFiles:
          {
            ShellCommand? command = null;
            CommandReview review;

            if (decision.Type == AgentActionType.ExecuteCommand)
            {
              if (string.IsNullOrWhiteSpace(decision.Command))
                throw new InvalidOperationException(
                    "LLM returned an empty command.");

              command = new ShellCommand(
                  Text: decision.Command,
                  WorkingDirectory: request.System.WorkingDirectory);

              review = _commandPolicy.Evaluate(command);
            }
            else
            {
              if (decision.Entries is null ||
                  decision.Entries.Count == 0)
              {
                throw new InvalidOperationException(
                    "LLM returned an empty file batch.");
              }

              review = new CommandReview(
                  CommandPermission.RequireApproval,
                  CommandSignal.None);
            }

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
                  $"Команду заблоковано політикою: {review.DenialReason}",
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
                assessment = await llm.RiskAnalyzer.AnalyzeAsync(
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
              catch (Exception ex)
              {
                return new AgentRunResult(
                    AgentRunStatus.Blocked,
                    "Не вдалося виконати перевірку ризиків: " + ex.Message +
                    " Виконання заблоковано.",
                    history.ToArray());
              }

              await interaction.ReportAsync(
                  new AgentProgress(
                      AgentProgressKind.RiskAssessed,
                      number,
                      "Оцінку безпеки отримано.",
                      Decision: decision,
                      Assessment: assessment),
                  cancellationToken);

              if (assessment.Verdict == RiskVerdict.Block)
              {
                return new AgentRunResult(
                    AgentRunStatus.Blocked,
                    $"Команду заблоковано аналізатором ризиків.",
                    history.ToArray());
              }

              bool approved =
                  await interaction.ConfirmCommandAsync(
                      decision,
                      review,
                      assessment,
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


            AgentStep step;

            if (decision.Type == AgentActionType.ExecuteCommand)
            {
              CommandExecutionResult result =
                  await _executor.ExecuteAsync(
                      command!,
                      cancellationToken);

              step = new AgentStep(
                  Type: AgentActionType.ExecuteCommand,
                  Action: decision.Command,
                  StandardOutput: result.StandardOutput,
                  StandardError: result.StandardError,
                  Succeeded: result.IsSuccessful,
                  ExitCode: result.ExitCode,
                  Duration: result.Duration,
                  TimedOut: result.TimedOut,
                  OutputTruncated: result.OutputTruncated,
                  ErrorTruncated: result.ErrorTruncated);
            }
            else
            {
              AgentToolResult result =
                  await _fileWriter.ExecuteAsync(
                      decision.Entries!,
                      request.System.WorkingDirectory,
                      cancellationToken);

              string manifest = string.Join(", ",
                  decision.Entries!.Select(e => e.Path));

              step = new AgentStep(
                  Type: AgentActionType.WriteFiles,
                  Action: $"write_files: {manifest}",
                  StandardOutput: result.Output,
                  StandardError: result.Error,
                  Succeeded: result.Succeeded,
                  ExitCode: null,
                  Duration: result.Duration,
                  WriteHandoff: result.Succeeded
                      ? decision.Message
                      : null,
                  WrittenEntries: result.Succeeded
                      ? decision.Entries
                      : null);
            }

            history.Add(step);
            await interaction.ReportAsync(
                new AgentProgress(
                    AgentProgressKind.CommandCompleted,
                    number,
                    step.Succeeded
                        ? "Дію виконано."
                        : "Дія завершилася помилкою.",
                    decision,
                    step),
                decision.Type == AgentActionType.WriteFiles
                    ? CancellationToken.None
                    : cancellationToken);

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
                  CommandSignal.None);

              bool approved =
                  await interaction.ConfirmCommandAsync(
                      decision,
                      review,
                      null,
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

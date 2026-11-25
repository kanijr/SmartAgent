using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using SmartAgent.Core.Agent;
using SmartAgent.Core.History;
using SmartAgent.Core.Interfaces;
using SmartAgent.Core.Security;

namespace SmartAgent.Infrastructure.Persistence;

public sealed class SqliteAgentHistoryStore : IAgentHistoryStore
{
  private readonly string _connectionString;
  private readonly SemaphoreSlim _initLock = new(1, 1);
  private volatile bool _initialized;

  private static readonly JsonSerializerOptions JsonOptions = new()
  {
    Converters = { new JsonStringEnumConverter() },
  };

  public string DatabasePath { get; }

  public SqliteAgentHistoryStore()
  {
    DatabasePath = SmartAgentPaths.DatabasePath;

    _connectionString = new SqliteConnectionStringBuilder
    {
      DataSource = DatabasePath,
      Mode = SqliteOpenMode.ReadWriteCreate,
      ForeignKeys = true,
      DefaultTimeout = 15
    }.ToString();
  }

  private async Task EnsureInitializedAsync(
      CancellationToken cancellationToken)
  {
    if (_initialized)
      return;

    await _initLock.WaitAsync(cancellationToken);

    try
    {
      if (_initialized)
        return;

      await Task.Run(InitializeDatabase, cancellationToken);

      _initialized = true;
    }
    finally
    {
      _initLock.Release();
    }
  }

  private void InitializeDatabase()
  {
    SmartAgentPaths.EnsureDataDirectory();

    using var connection = new SqliteConnection(
        _connectionString);

    connection.Open();

    using (var wal = connection.CreateCommand())
    {
      wal.CommandText = "PRAGMA journal_mode=WAL;";
      wal.ExecuteNonQuery();
    }

    using var versionCommand = connection.CreateCommand();
    versionCommand.CommandText = "PRAGMA user_version;";

    int version = Convert.ToInt32(
        versionCommand.ExecuteScalar());

    if (version > 1)
      throw new InvalidOperationException(
          "Database was created by a newer SmartAgent version.");

    if (version == 0)
    {
      using var schema = connection.CreateCommand();

      schema.CommandText = """
                CREATE TABLE IF NOT EXISTS Sessions (
                    Id TEXT PRIMARY KEY,
                    Title TEXT NOT NULL,
                    WorkingDirectory TEXT NOT NULL,
                    OperatingSystem TEXT NOT NULL,
                    Shell TEXT NOT NULL,
                    CreatedAtUtc TEXT NOT NULL,
                    UpdatedAtUtc TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS Runs (
                    Id TEXT PRIMARY KEY,
                    SessionId TEXT NOT NULL,
                    UserTask TEXT NOT NULL,
                    Status TEXT NOT NULL,
                    StartedAtUtc TEXT NOT NULL,
                    FinishedAtUtc TEXT,
                    Summary TEXT,
                    FOREIGN KEY (SessionId)
                        REFERENCES Sessions(Id) ON DELETE CASCADE
                );

                CREATE TABLE IF NOT EXISTS Events (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    RunId TEXT NOT NULL,
                    Kind TEXT NOT NULL,
                    StepNumber INTEGER NOT NULL,
                    PayloadJson TEXT NOT NULL,
                    CreatedAtUtc TEXT NOT NULL,
                    FOREIGN KEY (RunId)
                        REFERENCES Runs(Id) ON DELETE CASCADE
                );

                CREATE INDEX IF NOT EXISTS IX_Runs_Session
                    ON Runs(SessionId, StartedAtUtc);

                CREATE INDEX IF NOT EXISTS IX_Events_Run
                    ON Events(RunId, Id);

                PRAGMA user_version = 1;
                """;

      schema.ExecuteNonQuery();
    }
  }

  private async Task<T> ExecuteDbAsync<T>(
      Func<SqliteConnection, T> operation,
      CancellationToken cancellationToken)
  {
    await EnsureInitializedAsync(cancellationToken);

    return await Task.Run(() =>
    {
      cancellationToken.ThrowIfCancellationRequested();

      using var connection = new SqliteConnection(
              _connectionString);

      connection.Open();

      return operation(connection);
    }, cancellationToken);
  }

  private static string UtcNow() =>
      DateTimeOffset.UtcNow.ToString("O");

  private static DateTimeOffset ParseDate(string value) =>
      DateTimeOffset.Parse(
          value,
          CultureInfo.InvariantCulture,
          DateTimeStyles.RoundtripKind);



  public async Task<AgentHistoryRunIds> BeginRunAsync(
      AgentRequest request,
      CancellationToken cancellationToken = default)
  {
    Guid sessionId = request.SessionId ?? Guid.NewGuid();
    Guid runId = Guid.NewGuid();

    string now = UtcNow();

    string title = request.UserTask.Trim()
        .Replace("\r", " ")
        .Replace("\n", " ");

    if (title.Length > 96)
      title = title[..96] + "...";

    return await ExecuteDbAsync(connection =>
    {
      using var transaction = connection.BeginTransaction();

      if (request.SessionId is null)
      {
        using var session = connection.CreateCommand();
        session.Transaction = transaction;

        session.CommandText = """
                INSERT INTO Sessions (
                    Id, Title, WorkingDirectory,
                    OperatingSystem, Shell,
                    CreatedAtUtc, UpdatedAtUtc
                )
                VALUES (
                    $id, $title, $directory,
                    $os, $shell, $now, $now
                );
                """;

        session.Parameters.AddWithValue("$id", sessionId.ToString());
        session.Parameters.AddWithValue("$title", title);
        session.Parameters.AddWithValue("$directory", request.System.WorkingDirectory);
        session.Parameters.AddWithValue("$os", request.System.OperatingSystem);
        session.Parameters.AddWithValue("$shell", request.System.Shell);
        session.Parameters.AddWithValue("$now", now);

        session.ExecuteNonQuery();
      }
      else
      {
        using var check = connection.CreateCommand();
        check.Transaction = transaction;

        check.CommandText = """
                SELECT 1 FROM Sessions
                WHERE Id = $id
                LIMIT 1;
                """;

        check.Parameters.AddWithValue("$id", sessionId.ToString());

        if (check.ExecuteScalar() is null)
          throw new InvalidOperationException(
              "Сесію не знайдено.");

        using var active = connection.CreateCommand();
        active.Transaction = transaction;

        active.CommandText = """
                SELECT 1 FROM Runs
                WHERE SessionId = $sessionId
                  AND Status = 'Running'
                LIMIT 1;
                """;

        active.Parameters.AddWithValue(
            "$sessionId", sessionId.ToString());

        if (active.ExecuteScalar() is not null)
          throw new InvalidOperationException(
              "Сесія вже має незавершений запуск. " +
              "Потрібно перевірити його стан.");
      }

      using (var run = connection.CreateCommand())
      {
        run.Transaction = transaction;

        run.CommandText = """
                INSERT INTO Runs (
                    Id, SessionId, UserTask,
                    Status, StartedAtUtc
                )
                VALUES (
                    $id, $sessionId, $task,
                    'Running', $now
                );
                """;

        run.Parameters.AddWithValue("$id", runId.ToString());
        run.Parameters.AddWithValue("$sessionId", sessionId.ToString());
        run.Parameters.AddWithValue("$task", request.UserTask);
        run.Parameters.AddWithValue("$now", now);

        run.ExecuteNonQuery();
      }

      transaction.Commit();

      return new AgentHistoryRunIds(
          sessionId, runId);

    }, cancellationToken);
  }


  public async Task<IReadOnlyList<AgentHistoryRun>> GetRunsAsync(
      Guid sessionId,
      CancellationToken cancellationToken = default)
  {
    return await ExecuteDbAsync<IReadOnlyList<AgentHistoryRun>>(
        connection =>
        {
          using var command = connection.CreateCommand();

          command.CommandText = """
                SELECT
                    Id,
                    SessionId,
                    UserTask,
                    Status,
                    Summary,
                    StartedAtUtc,
                    FinishedAtUtc
                FROM Runs
                WHERE SessionId = $sessionId
                ORDER BY StartedAtUtc ASC, rowid ASC;
                """;

          command.Parameters.AddWithValue("$sessionId", sessionId.ToString());

          var runs = new List<AgentHistoryRun>();

          using var reader = command.ExecuteReader();

          while (reader.Read())
          {
            runs.Add(new AgentHistoryRun(
                Guid.Parse(reader.GetString(0)),
                Guid.Parse(reader.GetString(1)),
                reader.GetString(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                ParseDate(reader.GetString(5)),
                reader.IsDBNull(6) ? null : ParseDate(reader.GetString(6))
            ));
          }

          return runs;
        },
        cancellationToken);
  }


  private async Task AppendEventAsync(
      Guid runId,
      string kind,
      int stepNumber,
      string payloadJson,
      CancellationToken cancellationToken)
  {
    string now = UtcNow();

    await ExecuteDbAsync(connection =>
    {
      using var transaction = connection.BeginTransaction();

      using var command = connection.CreateCommand();
      command.Transaction = transaction;

      command.CommandText = """
            INSERT INTO Events (
                RunId, Kind, StepNumber,
                PayloadJson, CreatedAtUtc
            )
            VALUES (
                $runId, $kind, $step,
                $payload, $now
            );

            UPDATE Sessions
            SET UpdatedAtUtc = $now
            WHERE Id = (
                SELECT SessionId
                FROM Runs
                WHERE Id = $runId
            );
            """;

      command.Parameters.AddWithValue("$runId", runId.ToString());

      command.Parameters.AddWithValue("$kind", kind);
      command.Parameters.AddWithValue("$step", stepNumber);
      command.Parameters.AddWithValue("$payload", payloadJson);
      command.Parameters.AddWithValue("$now", now);

      command.ExecuteNonQuery();
      transaction.Commit();

      return true;
    }, cancellationToken);
  }

  public Task AppendProgressAsync(
      Guid runId,
      AgentProgress progress,
      CancellationToken cancellationToken = default)
  {
    string json = JsonSerializer.Serialize(
        progress, JsonOptions);

    return AppendEventAsync(
        runId,
        progress.Kind.ToString(),
        progress.StepNumber,
        json,
        cancellationToken);
  }

  public Task AppendApprovalAsync(
      Guid runId,
      int stepNumber,
      AgentDecision decision,
      CommandReview review,
      RiskAssessment? assessment,
      bool? approved,
      CancellationToken cancellationToken = default)
  {
    string kind = approved switch
    {
      true => "ApprovalGranted",
      false => "ApprovalRejected",
      null => "ApprovalRequested"
    };

    string json = JsonSerializer.Serialize(
        new
        {
          decision,
          review,
          assessment,
          approved
        },
        JsonOptions);

    return AppendEventAsync(
        runId,
        kind,
        stepNumber,
        json,
        cancellationToken);
  }


  public async Task CompleteRunAsync(
      Guid runId,
      string status,
      string? summary,
      CancellationToken cancellationToken = default)
  {
    string now = UtcNow();

    await ExecuteDbAsync(connection =>
    {
      using var transaction = connection.BeginTransaction();

      using var command = connection.CreateCommand();
      command.Transaction = transaction;

      command.CommandText = """
            UPDATE Runs
            SET Status = $status,
                Summary = $summary,
                FinishedAtUtc = $now
            WHERE Id = $runId;

            UPDATE Sessions
            SET UpdatedAtUtc = $now
            WHERE Id = (
                SELECT SessionId
                FROM Runs
                WHERE Id = $runId
            );
            """;

      command.Parameters.AddWithValue("$runId", runId.ToString());

      command.Parameters.AddWithValue("$status", status);
      command.Parameters.AddWithValue("$summary", (object?)summary ?? DBNull.Value);
      command.Parameters.AddWithValue("$now", now);

      command.ExecuteNonQuery();
      transaction.Commit();

      return true;
    }, cancellationToken);
  }


  public async Task<AgentSessionContext> LoadSessionContextAsync(
      Guid sessionId,
      CancellationToken cancellationToken = default)
  {
    return await ExecuteDbAsync(connection =>
    {
      SystemContext system;

      using (var command = connection.CreateCommand())
      {
        command.CommandText = """
                SELECT
                    OperatingSystem,
                    Shell,
                    WorkingDirectory
                FROM Sessions
                WHERE Id = $id;
                """;

        command.Parameters.AddWithValue(
            "$id", sessionId.ToString());

        using var reader = command.ExecuteReader();

        if (!reader.Read())
          throw new InvalidOperationException(
              "Сесію не знайдено.");

        system = new SystemContext(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2));
      }

      var conversation = new List<AgentConversationMessage>();
      string? originalTask = null;
      string lastStatus = "";

      using (var command = connection.CreateCommand())
      {
        command.CommandText = """
                SELECT UserTask, Status, Summary
                FROM Runs
                WHERE SessionId = $sessionId
                ORDER BY StartedAtUtc ASC, rowid ASC;
                """;

        command.Parameters.AddWithValue(
            "$sessionId", sessionId.ToString());

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
          string userTask = reader.GetString(0);
          string status = reader.GetString(1);

          originalTask ??= userTask;
          lastStatus = status;

          conversation.Add(
              new AgentConversationMessage(
                  "user",
                  ShortenForContext(userTask, 1200)));

          if (!reader.IsDBNull(2))
          {
            string summary = reader.GetString(2);

            if (!string.IsNullOrWhiteSpace(summary))
            {
              conversation.Add(
                  new AgentConversationMessage(
                      "assistant",
                      $"[{status}] " +
                      ShortenForContext(summary, 1000)));
            }
          }
        }
      }

      if (originalTask is null)
        throw new InvalidOperationException(
            "Сесія не містить жодного запуску.");

      if (lastStatus == "Running")
        throw new InvalidOperationException(
            "Попередній запуск ще має статус Running. " +
            "Автоматичне продовження заблоковано.");

      var recentSteps = new List<AgentStep>();

      using (var command = connection.CreateCommand())
      {
        command.CommandText = """
                SELECT e.PayloadJson
                FROM Events e
                JOIN Runs r ON r.Id = e.RunId
                WHERE r.SessionId = $sessionId
                  AND e.Kind = 'CommandCompleted'
                ORDER BY e.Id DESC
                LIMIT 6;
                """;

        command.Parameters.AddWithValue(
            "$sessionId", sessionId.ToString());

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
          string json = reader.GetString(0);

          var progress =
              JsonSerializer.Deserialize<AgentProgress>(
                  json, JsonOptions);

          if (progress?.Step is not null)
            recentSteps.Add(progress.Step);
        }
      }

      recentSteps.Reverse();

      return new AgentSessionContext(
          SessionId: sessionId,
          OriginalTask: originalTask,
          System: system,
          Conversation: conversation.TakeLast(12).ToArray(),
          RecentSteps: recentSteps,
          LastRunStatus: lastStatus);

    }, cancellationToken);
  }

  private static string ShortenForContext(
      string text,
      int maxLength)
  {
    if (text.Length <= maxLength)
      return text;

    return text[..maxLength] + "\n[Text shortened]";
  }


  public async Task<IReadOnlyList<AgentSessionSummary>> GetSessionsAsync(
      int limit = 100,
      CancellationToken cancellationToken = default)
  {
    return await ExecuteDbAsync<IReadOnlyList<AgentSessionSummary>>(
        connection =>
        {
          using var command = connection.CreateCommand();

          command.CommandText = """
                SELECT
                    s.Id,
                    s.Title,
                    s.UpdatedAtUtc,
                    COALESCE((
                        SELECT r.Status
                        FROM Runs r
                        WHERE r.SessionId = s.Id
                        ORDER BY r.StartedAtUtc DESC
                        LIMIT 1
                    ), ''),
                    s.WorkingDirectory
                FROM Sessions s
                ORDER BY s.UpdatedAtUtc DESC
                LIMIT $limit;
                """;

          command.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 200));

          var result = new List<AgentSessionSummary>();

          using var reader = command.ExecuteReader();

          while (reader.Read())
          {
            result.Add(new AgentSessionSummary(
                Guid.Parse(reader.GetString(0)),
                reader.GetString(1),
                ParseDate(reader.GetString(2)),
                reader.GetString(3),
                reader.GetString(4)));
          }

          return result;
        },
        cancellationToken);
  }

  public async Task<IReadOnlyList<AgentHistoryEvent>> GetEventsAsync(
      Guid sessionId,
      CancellationToken cancellationToken = default)
  {
    return await ExecuteDbAsync<IReadOnlyList<AgentHistoryEvent>>(
        connection =>
        {
          using var command = connection.CreateCommand();

          command.CommandText = """
                SELECT
                    e.Id,
                    e.RunId,
                    e.Kind,
                    e.StepNumber,
                    e.PayloadJson,
                    e.CreatedAtUtc
                FROM Events e
                JOIN Runs r ON r.Id = e.RunId
                WHERE r.SessionId = $sessionId
                ORDER BY e.Id ASC;
                """;

          command.Parameters.AddWithValue("$sessionId", sessionId.ToString());

          var result = new List<AgentHistoryEvent>();

          using var reader = command.ExecuteReader();

          while (reader.Read())
          {
            result.Add(new AgentHistoryEvent(
                reader.GetInt64(0),
                Guid.Parse(reader.GetString(1)),
                reader.GetString(2),
                reader.GetInt32(3),
                reader.GetString(4),
                ParseDate(reader.GetString(5))));
          }

          return result;
        },
        cancellationToken);
  }


  public async Task DeleteSessionAsync(
      Guid sessionId,
      CancellationToken cancellationToken = default)
  {
    await ExecuteDbAsync(connection =>
    {
      using var command = connection.CreateCommand();

      command.CommandText = """
            DELETE FROM Sessions
            WHERE Id = $sessionId
              AND NOT EXISTS (
                  SELECT 1
                  FROM Runs
                  WHERE SessionId = $sessionId
                    AND Status = 'Running'
              );
            """;

      command.Parameters.AddWithValue(
          "$sessionId", sessionId.ToString());

      int deleted = command.ExecuteNonQuery();

      if (deleted == 0)
      {
        throw new InvalidOperationException(
            "Сесію не знайдено або вона має активний запуск.");
      }

      return true;
    }, cancellationToken);
  }

}

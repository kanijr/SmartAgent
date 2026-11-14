
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SmartAgent.Core.Interfaces;
using SmartAgent.Core.Llm;

namespace SmartAgent.Infrastructure.Persistence;

public sealed class SqliteLlmSettingsStore : ILlmSettingsStore
{
  private readonly string _connectionString;

  public SqliteLlmSettingsStore()
  {
    _connectionString = new SqliteConnectionStringBuilder
    {
      DataSource = SmartAgentPaths.DatabasePath,
      Mode = SqliteOpenMode.ReadWriteCreate,
      DefaultTimeout = 15
    }.ToString();
  }

  public Task<LlmSettings?> LoadAsync(
      CancellationToken cancellationToken = default)
  {
    return Task.Run(() =>
    {
      cancellationToken.ThrowIfCancellationRequested();

      using var connection = OpenConnection();

      using var command = connection.CreateCommand();
      command.CommandText = """
                SELECT Json
                FROM LlmConfiguration
                WHERE Id = 1;
                """;

      string? json = command.ExecuteScalar() as string;

      return json is null
              ? null
              : JsonSerializer.Deserialize<LlmSettings>(json)
                  ?? throw new InvalidOperationException(
                      "Некоректні збережені налаштування LLM.");
    }, cancellationToken);
  }

  public Task SaveAsync(
      LlmSettings settings,
      CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrWhiteSpace(settings.ProviderId) ||
    string.IsNullOrWhiteSpace(settings.ModelId) ||
    !Guid.TryParseExact(
        settings.CredentialId, "N", out _))
    {
      throw new ArgumentException(
          "Некоректна конфігурація моделі.");
    }

    string json = JsonSerializer.Serialize(settings);

    return Task.Run(() =>
    {
      cancellationToken.ThrowIfCancellationRequested();

      using var connection = OpenConnection();
      using var command = connection.CreateCommand();

      command.CommandText = """
                INSERT INTO LlmConfiguration
                    (Id, Json, UpdatedAtUtc)
                VALUES
                    (1, $json, $updated)
                ON CONFLICT(Id) DO UPDATE SET
                    Json = excluded.Json,
                    UpdatedAtUtc = excluded.UpdatedAtUtc;
                """;

      command.Parameters.AddWithValue("$json", json);
      command.Parameters.AddWithValue(
              "$updated", DateTimeOffset.UtcNow.ToString("O"));

      command.ExecuteNonQuery();
    }, cancellationToken);
  }

  private SqliteConnection OpenConnection()
  {
    SmartAgentPaths.EnsureDataDirectory();

    var connection = new SqliteConnection(_connectionString);
    connection.Open();

    try
    {
      using var command = connection.CreateCommand();

      command.CommandText = """
                CREATE TABLE IF NOT EXISTS LlmConfiguration (
                    Id INTEGER PRIMARY KEY CHECK(Id = 1),
                    Json TEXT NOT NULL,
                    UpdatedAtUtc TEXT NOT NULL
                );
                """;

      command.ExecuteNonQuery();

      if (OperatingSystem.IsLinux())
      {
        File.SetUnixFileMode(
            SmartAgentPaths.DatabasePath,
            UnixFileMode.UserRead |
            UnixFileMode.UserWrite);
      }

      return connection;
    }
    catch
    {
      connection.Dispose();
      throw;
    }
  }
}

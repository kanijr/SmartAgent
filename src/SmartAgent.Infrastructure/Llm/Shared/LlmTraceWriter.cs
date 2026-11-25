
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace SmartAgent.Infrastructure.Llm.OpenAi;

internal static class LlmTraceWriter
{
  public static bool Enabled =>
      Environment.GetEnvironmentVariable(
          "SMARTAGENT_LLM_TRACE") == "1";

  public static async Task WriteAsync(
      string requestId,
      string phase,
      object data,
      CancellationToken cancellationToken = default)
  {
    if (!Enabled)
      return;

    string directory = Path.Combine(
        Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData),
        "SmartAgent",
        "debug",
        "llm");

    Directory.CreateDirectory(directory);

    string filePath = Path.Combine(
        directory,
        $"{requestId}_{phase}.json");

    string json = JsonSerializer.Serialize(
        data,
        new JsonSerializerOptions
        {
          WriteIndented = true,
          Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });

    await File.WriteAllTextAsync(
        filePath,
        json,
        new UTF8Encoding(false),
        cancellationToken);
  }
}

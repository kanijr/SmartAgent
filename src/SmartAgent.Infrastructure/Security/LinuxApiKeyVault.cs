
using System.Diagnostics;
using System.Text;
using SmartAgent.Core.Interfaces;
using System.Runtime.Versioning;
namespace SmartAgent.Infrastructure.Security;

[SupportedOSPlatform("linux")]
public sealed class LinuxApiKeyVault : IApiKeyVault
{
  public async Task SaveAsync(
      string credentialId,
      string apiKey,
      CancellationToken cancellationToken = default)
  {
    ValidateId(credentialId);
    ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

    var result = await RunAsync(
        "store",
        credentialId,
        apiKey,
        cancellationToken);

    if (result.ExitCode != 0)
      throw new InvalidOperationException(
          "Не вдалося зберегти ключ у Linux Secret Service.");
  }

  public async Task<string?> ReadAsync(
      string credentialId,
      CancellationToken cancellationToken = default)
  {
    ValidateId(credentialId);

    var result = await RunAsync(
        "lookup",
        credentialId,
        null,
        cancellationToken);

    if (result.ExitCode == 1)
      return null;

    if (result.ExitCode != 0)
      throw new InvalidOperationException(
          "Не вдалося прочитати ключ із Linux Secret Service.");

    string key = result.Output.TrimEnd('\r', '\n');

    return key.Length == 0 ? null : key;
  }

  public async Task DeleteAsync(
      string credentialId,
      CancellationToken cancellationToken = default)
  {
    ValidateId(credentialId);

    var result = await RunAsync(
        "clear",
        credentialId,
        null,
        cancellationToken);

    if (result.ExitCode != 0)
      throw new InvalidOperationException(
          "Не вдалося видалити ключ із Linux Secret Service.");
  }

  private static async Task<(int ExitCode, string Output)> RunAsync(
      string operation,
      string credentialId,
      string? input,
      CancellationToken cancellationToken)
  {
    if (!OperatingSystem.IsLinux())
      throw new PlatformNotSupportedException();

    var startInfo = new ProcessStartInfo
    {
      FileName = "secret-tool",
      UseShellExecute = false,
      RedirectStandardInput = true,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
      StandardInputEncoding = new UTF8Encoding(false),
      StandardOutputEncoding = Encoding.UTF8,
      StandardErrorEncoding = Encoding.UTF8,
      CreateNoWindow = true
    };

    startInfo.ArgumentList.Add(operation);

    if (operation == "store")
      startInfo.ArgumentList.Add("--label=SmartAgent API Key");

    startInfo.ArgumentList.Add("service");
    startInfo.ArgumentList.Add("SmartAgent");
    startInfo.ArgumentList.Add("credential");
    startInfo.ArgumentList.Add(credentialId);

    using var process = new Process
    {
      StartInfo = startInfo
    };

    try
    {
      if (!process.Start())
        throw new InvalidOperationException(
            "Не вдалося запустити secret-tool.");
    }
    catch (System.ComponentModel.Win32Exception ex)
    {
      throw new InvalidOperationException(
          "Не знайдено secret-tool. " +
          "Встанови пакет libsecret-tools.", ex);
    }

    try
    {
      Task<string> outputTask =
          process.StandardOutput.ReadToEndAsync(cancellationToken);

      Task<string> errorTask =
          process.StandardError.ReadToEndAsync(cancellationToken);

      if (input is not null)
      {
        await process.StandardInput.WriteAsync(
            input.AsMemory(),
            cancellationToken);

        await process.StandardInput.FlushAsync(
            cancellationToken);
      }

      process.StandardInput.Close();

      await process.WaitForExitAsync(cancellationToken);

      string output = await outputTask;
      _ = await errorTask;

      return (process.ExitCode, output);
    }
    catch
    {
      if (!process.HasExited)
        process.Kill(entireProcessTree: true);

      throw;
    }
  }

  private static void ValidateId(string id)
  {
    if (!Guid.TryParseExact(id, "N", out _))
      throw new ArgumentException(
          "Некоректний ідентифікатор секрету.");
  }
}

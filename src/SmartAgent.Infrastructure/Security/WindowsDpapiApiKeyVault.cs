
using System.Security.Cryptography;
using System.Text;
using SmartAgent.Core.Interfaces;
using SmartAgent.Infrastructure.Persistence;
using System.Runtime.Versioning;

namespace SmartAgent.Infrastructure.Security;

[SupportedOSPlatform("windows")]
public sealed class WindowsDpapiApiKeyVault : IApiKeyVault
{
  private readonly string _directory = Path.Combine(
      SmartAgentPaths.DataDirectory,
      "secrets");

  public async Task SaveAsync(
      string credentialId,
      string apiKey,
      CancellationToken cancellationToken = default)
  {
    ValidateId(credentialId);
    ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

    Directory.CreateDirectory(_directory);

    byte[] plaintext = Encoding.UTF8.GetBytes(apiKey);

    try
    {
      byte[] encrypted = ProtectedData.Protect(
          plaintext,
          null,
          DataProtectionScope.CurrentUser);

      string destination = GetPath(credentialId);

      string temporary = Path.Combine(
          _directory,
          $"{Guid.NewGuid():N}.tmp");

      try
      {
        await File.WriteAllBytesAsync(
            temporary, encrypted, cancellationToken);

        File.Move(
            temporary,
            destination,
            overwrite: true);
      }
      finally
      {
        if (File.Exists(temporary))
          File.Delete(temporary);
      }
    }
    finally
    {
      CryptographicOperations.ZeroMemory(plaintext);
    }
  }

  public async Task<string?> ReadAsync(
      string credentialId,
      CancellationToken cancellationToken = default)
  {
    ValidateId(credentialId);

    string path = GetPath(credentialId);

    if (!File.Exists(path))
      return null;

    byte[] encrypted =
        await File.ReadAllBytesAsync(path, cancellationToken);

    byte[] plaintext = ProtectedData.Unprotect(
        encrypted,
        null,
        DataProtectionScope.CurrentUser);

    try
    {
      return Encoding.UTF8.GetString(plaintext);
    }
    finally
    {
      CryptographicOperations.ZeroMemory(plaintext);
    }
  }

  public Task DeleteAsync(
      string credentialId,
      CancellationToken cancellationToken = default)
  {
    ValidateId(credentialId);
    cancellationToken.ThrowIfCancellationRequested();

    string path = GetPath(credentialId);

    if (File.Exists(path))
      File.Delete(path);

    return Task.CompletedTask;
  }

  private string GetPath(string id) =>
      Path.Combine(_directory, id + ".bin");

  private static void ValidateId(string id)
  {
    if (!Guid.TryParseExact(id, "N", out _))
      throw new ArgumentException(
          "Некоректний ідентифікатор секрету.");
  }
}

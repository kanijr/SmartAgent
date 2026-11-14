
namespace SmartAgent.Core.Interfaces;

public interface IApiKeyVault
{
  Task SaveAsync(
      string credentialId,
      string apiKey,
      CancellationToken cancellationToken = default);

  Task<string?> ReadAsync(
      string credentialId,
      CancellationToken cancellationToken = default);

  Task DeleteAsync(
      string credentialId,
      CancellationToken cancellationToken = default);
}

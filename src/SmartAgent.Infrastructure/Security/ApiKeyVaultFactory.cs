
using SmartAgent.Core.Interfaces;

namespace SmartAgent.Infrastructure.Security;

public static class ApiKeyVaultFactory
{
  public static IApiKeyVault Create()
  {
    if (OperatingSystem.IsWindows())
      return new WindowsDpapiApiKeyVault();

    if (OperatingSystem.IsLinux())
      return new LinuxApiKeyVault();

    throw new PlatformNotSupportedException(
        "Для цієї ОС сховище API-ключів не реалізовано.");
  }
}

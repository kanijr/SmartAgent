namespace SmartAgent.Core.Llm;

public sealed record LlmSettings(
    string ProviderId,
    string ModelId,
    string CredentialId
);

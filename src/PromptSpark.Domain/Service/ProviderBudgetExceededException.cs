namespace PromptSpark.Domain.Service;

/// <summary>A configured execution limit refused the call before it reached the provider. The message is safe to show to visitors.</summary>
public sealed class ProviderBudgetExceededException(string message) : Exception(message);

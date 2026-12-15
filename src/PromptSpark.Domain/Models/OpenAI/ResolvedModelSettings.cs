namespace PromptSpark.Domain.Models.OpenAI;

public sealed record ResolvedModelSettings(
    string Profile,
    string RequestedModel,
    string? ReasoningEffort,
    int MaxCompletionTokens,
    double? Temperature,
    double? TopP,
    double? FrequencyPenalty,
    bool SupportsStrictSchema,
    IReadOnlyDictionary<string, string> Sources,
    IReadOnlyList<string> Omissions)
{
    public static TimeSpan OperationTimeout { get; } = TimeSpan.FromSeconds(90);

    public static CancellationTokenSource CreateDeadline(CancellationToken caller)
    {
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(caller);
        deadline.CancelAfter(OperationTimeout);
        return deadline;
    }
}

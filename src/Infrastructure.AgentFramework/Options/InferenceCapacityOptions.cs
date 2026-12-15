using System.ComponentModel.DataAnnotations;

namespace Goodtocode.AgentStart.Infrastructure.AgentFramework.Options;

/// <summary>Controls bounded inference concurrency, queueing, and transient retries.</summary>
public sealed class InferenceCapacityOptions
{
    public const string SectionName = "InferenceCapacity";

    [Range(1, 128)]
    public int ChatMaxConcurrentRequests { get; set; } = 4;

    [Range(1, 128)]
    public int ToolMaxConcurrentRequests { get; set; } = 4;

    [Range(1, 128)]
    public int ToolReasoningMaxConcurrentRequests { get; set; } = 4;

    [Range(1, 300)]
    public int MaxQueueWaitSeconds { get; set; } = 30;

    [Range(0, 5)]
    public int MaxRetryAttempts { get; set; } = 2;

    public bool UseRetryAfterHeader { get; set; } = true;

    [Range(1, 60_000)]
    public int RetryBaseDelayMilliseconds { get; set; } = 750;

    [Range(1, 300)]
    public int MaxRetryDelaySeconds { get; set; } = 30;

    public int GetMaxConcurrentRequests(InferencePurpose purpose) => purpose switch
    {
        InferencePurpose.Chat => ChatMaxConcurrentRequests,
        InferencePurpose.Tool => ToolMaxConcurrentRequests,
        InferencePurpose.ToolReasoning => ToolReasoningMaxConcurrentRequests,
        _ => throw new ArgumentOutOfRangeException(nameof(purpose))
    };
}

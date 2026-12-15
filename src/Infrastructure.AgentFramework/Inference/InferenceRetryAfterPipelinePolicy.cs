using System.ClientModel.Primitives;

namespace Goodtocode.AgentStart.Infrastructure.AgentFramework.Inference;

public sealed class InferenceRetryAfterPipelinePolicy(InferenceRetryAfterAccessor accessor) : PipelinePolicy
{
    public override void Process(
        PipelineMessage message,
        IReadOnlyList<PipelinePolicy> pipeline,
        int currentIndex)
    {
        ProcessNext(message, pipeline, currentIndex);
        Capture(message);
    }

    public override async ValueTask ProcessAsync(
        PipelineMessage message,
        IReadOnlyList<PipelinePolicy> pipeline,
        int currentIndex)
    {
        await ProcessNextAsync(message, pipeline, currentIndex).ConfigureAwait(false);
        Capture(message);
    }

    private void Capture(PipelineMessage message)
    {
        if (message.Response?.Status == 429
            && message.Response.Headers.TryGetValue("Retry-After", out var value))
        {
            if (value is not null)
            {
                accessor.Capture(value);
            }
        }
    }
}

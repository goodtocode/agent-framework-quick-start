using Microsoft.Extensions.AI;

namespace Goodtocode.AgentStart.Infrastructure.AgentFramework.Inference;

public sealed class InferenceCapacityChatClient(
    IChatClient innerClient,
    IInferenceCapacityManager capacity,
    InferencePurpose purpose,
    string deployment) : DelegatingChatClient(innerClient)
{
    public override Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
        => capacity.ExecuteAsync(
            purpose,
            deployment,
            token => base.GetResponseAsync(messages, options, token),
            cancellationToken);

    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
        => capacity.ExecuteStreamingAsync(
            purpose,
            deployment,
            token => base.GetStreamingResponseAsync(messages, options, token),
            cancellationToken);
}

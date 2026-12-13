namespace Goodtocode.AgentStart.Infrastructure.AgentFramework.Inference;

public interface IInferenceCapacityManager
{
    Task<T> ExecuteAsync<T>(
        InferencePurpose purpose,
        string deployment,
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken);

    IAsyncEnumerable<T> ExecuteStreamingAsync<T>(
        InferencePurpose purpose,
        string deployment,
        Func<CancellationToken, IAsyncEnumerable<T>> operation,
        CancellationToken cancellationToken);
}

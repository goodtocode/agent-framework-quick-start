using System.ClientModel;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;
using Goodtocode.AgentStart.Core.Application.Common.Exceptions;
using Goodtocode.AgentStart.Infrastructure.AgentFramework.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Goodtocode.AgentStart.Infrastructure.AgentFramework.Inference;

public sealed class InferenceCapacityManager : IInferenceCapacityManager, IDisposable
{
    public const string MeterName = "Goodtocode.AgentStart.InferenceCapacity";

    private readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new(StringComparer.Ordinal);
    private readonly InferenceCapacityOptions _options;
    private readonly InferenceRetryAfterAccessor _retryAfter;
    private readonly ILogger<InferenceCapacityManager> _logger;
    private readonly Meter _meter = new(MeterName);
    private readonly Counter<long> _queued;
    private readonly Counter<long> _admitted;
    private readonly Counter<long> _providerRateLimits;
    private readonly Counter<long> _retries;
    private readonly Counter<long> _queueTimeouts;
    private readonly Histogram<double> _queueWait;
    private readonly UpDownCounter<long> _active;

    public InferenceCapacityManager(
        IOptions<InferenceCapacityOptions> options,
        InferenceRetryAfterAccessor retryAfter,
        ILogger<InferenceCapacityManager> logger)
    {
        _options = options.Value;
        _retryAfter = retryAfter;
        _logger = logger;
        _queued = _meter.CreateCounter<long>("inference.capacity.queued");
        _admitted = _meter.CreateCounter<long>("inference.capacity.admitted");
        _providerRateLimits = _meter.CreateCounter<long>("inference.provider.rate_limit");
        _retries = _meter.CreateCounter<long>("inference.capacity.retries");
        _queueTimeouts = _meter.CreateCounter<long>("inference.capacity.queue_timeouts");
        _queueWait = _meter.CreateHistogram<double>("inference.capacity.queue_wait", "ms");
        _active = _meter.CreateUpDownCounter<long>("inference.capacity.active");
    }

    public async Task<T> ExecuteAsync<T>(
        InferencePurpose purpose,
        string deployment,
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken)
    {
        using var lease = await AcquireAsync(purpose, deployment, cancellationToken).ConfigureAwait(false);
        var attempt = 0;

        while (true)
        {
            _retryAfter.BeginAttempt();
            try
            {
                return await operation(cancellationToken).ConfigureAwait(false);
            }
            catch (ClientResultException exception) when (exception.Status == 429)
            {
                var retryAfter = _options.UseRetryAfterHeader ? _retryAfter.Consume() : null;
                RecordProviderRateLimit(purpose, deployment);

                if (attempt >= _options.MaxRetryAttempts)
                {
                    throw CustomTooManyRequestsException.CreateInferenceCapacity(retryAfter, exception);
                }

                attempt++;
                var delay = retryAfter ?? CalculateBackoff(attempt);
                RecordRetry(purpose, deployment);
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }
            catch (ClientResultException exception) when (IsTransient(exception))
            {
                _retryAfter.Consume();
                if (attempt >= _options.MaxRetryAttempts)
                {
                    throw;
                }

                attempt++;
                RecordRetry(purpose, deployment);
                await Task.Delay(CalculateBackoff(attempt), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public async IAsyncEnumerable<T> ExecuteStreamingAsync<T>(
        InferencePurpose purpose,
        string deployment,
        Func<CancellationToken, IAsyncEnumerable<T>> operation,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var lease = await AcquireAsync(purpose, deployment, cancellationToken).ConfigureAwait(false);
        _retryAfter.BeginAttempt();

        IAsyncEnumerator<T>? enumerator = null;
        try
        {
            enumerator = operation(cancellationToken).GetAsyncEnumerator(cancellationToken);
            while (true)
            {
                bool moved;
                try
                {
                    moved = await enumerator.MoveNextAsync().ConfigureAwait(false);
                }
                catch (ClientResultException exception) when (exception.Status == 429)
                {
                    var retryAfter = _options.UseRetryAfterHeader ? _retryAfter.Consume() : null;
                    RecordProviderRateLimit(purpose, deployment);
                    throw CustomTooManyRequestsException.CreateInferenceCapacity(retryAfter, exception);
                }

                if (!moved)
                {
                    yield break;
                }

                yield return enumerator.Current;
            }
        }
        finally
        {
            if (enumerator is not null)
            {
                await enumerator.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    public void Dispose()
    {
        foreach (var gate in _gates.Values)
        {
            gate.Dispose();
        }

        _meter.Dispose();
    }

    private async Task<CapacityLease> AcquireAsync(
        InferencePurpose purpose,
        string deployment,
        CancellationToken cancellationToken)
    {
        var queueTags = CreateTags(purpose, deployment, "queued");
        var gateKey = $"{purpose}:{deployment}";
        var gate = _gates.GetOrAdd(gateKey, _ =>
            new SemaphoreSlim(
                _options.GetMaxConcurrentRequests(purpose),
                _options.GetMaxConcurrentRequests(purpose)));
        var stopwatch = Stopwatch.StartNew();
        using var queueTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        queueTimeout.CancelAfter(TimeSpan.FromSeconds(_options.MaxQueueWaitSeconds));

        if (gate.CurrentCount == 0)
        {
            _queued.Add(1, queueTags);
        }

        try
        {
            await gate.WaitAsync(queueTimeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _queueTimeouts.Add(1, CreateTags(purpose, deployment, "queue_timeout"));
            _logger.LogWarning(
                "Inference capacity queue timed out for purpose {Purpose} and deployment {Deployment}",
                purpose,
                deployment);
            throw CustomTooManyRequestsException.CreateInferenceCapacity(
                TimeSpan.FromSeconds(_options.MaxQueueWaitSeconds));
        }

        stopwatch.Stop();
        var admissionTags = CreateTags(purpose, deployment, "admitted");
        _queueWait.Record(stopwatch.Elapsed.TotalMilliseconds, admissionTags);
        _admitted.Add(1, admissionTags);
        _active.Add(1, admissionTags);
        return new CapacityLease(gate, () => _active.Add(-1, admissionTags));
    }

    private void RecordProviderRateLimit(InferencePurpose purpose, string deployment)
        => _providerRateLimits.Add(1, CreateTags(purpose, deployment, "rate_limited"));

    private void RecordRetry(InferencePurpose purpose, string deployment)
        => _retries.Add(1, CreateTags(purpose, deployment, "retry"));

    private TimeSpan CalculateBackoff(int attempt)
    {
        var exponentialMilliseconds = _options.RetryBaseDelayMilliseconds * Math.Pow(2, attempt - 1);
        var jitter = Random.Shared.NextDouble() * exponentialMilliseconds * 0.2;
        var delay = Math.Min(
            exponentialMilliseconds + jitter,
            TimeSpan.FromSeconds(_options.MaxRetryDelaySeconds).TotalMilliseconds);
        return TimeSpan.FromMilliseconds(delay);
    }

    private static bool IsTransient(ClientResultException exception)
        => exception.Status is 408 or 500 or 502 or 503 or 504;

    private static TagList CreateTags(InferencePurpose purpose, string deployment, string result)
        => new()
        {
            { "inference.purpose", purpose.ToString() },
            { "inference.deployment", deployment },
            { "inference.result", result }
        };

    private sealed class CapacityLease(SemaphoreSlim gate, Action released) : IDisposable
    {
        public void Dispose()
        {
            gate.Release();
            released();
        }
    }
}

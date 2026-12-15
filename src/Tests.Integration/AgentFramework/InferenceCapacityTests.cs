using System.ClientModel;
using System.ClientModel.Primitives;
using System.Text;
using Goodtocode.AgentStart.Api.Clients;
using Goodtocode.AgentStart.Core.Application.Common.Exceptions;
using Goodtocode.AgentStart.Infrastructure.AgentFramework;
using Goodtocode.AgentStart.Infrastructure.AgentFramework.Inference;
using Goodtocode.AgentStart.Infrastructure.AgentFramework.Options;
using Goodtocode.AgentStart.Presentation.Api.Common.Exceptions;
using Goodtocode.AgentStart.Presentation.Web.Infrastructure.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Goodtocode.AgentStart.Tests.Integration.AgentFramework;

[TestClass]
public sealed class InferenceCapacityTests
{
    [TestMethod]
    public async Task LimitsConcurrentOperationsByPurposeAndDeployment()
    {
        using var manager = CreateManager(new InferenceCapacityOptions
        {
            ChatMaxConcurrentRequests = 1
        });
        var firstEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = manager.ExecuteAsync(InferencePurpose.Chat, "deployment", async _ =>
        {
            firstEntered.SetResult();
            await releaseFirst.Task;
            return 1;
        }, CancellationToken.None);
        await firstEntered.Task;

        var second = manager.ExecuteAsync(InferencePurpose.Chat, "deployment", _ =>
        {
            secondEntered.SetResult();
            return Task.FromResult(2);
        }, CancellationToken.None);

        Assert.IsFalse(secondEntered.Task.IsCompleted);
        releaseFirst.SetResult();
        Assert.AreEqual(1, await first);
        Assert.AreEqual(2, await second);
    }

    [TestMethod]
    public async Task QueueTimeoutReturnsSafeCapacityException()
    {
        using var manager = CreateManager(new InferenceCapacityOptions
        {
            ChatMaxConcurrentRequests = 1,
            MaxQueueWaitSeconds = 0
        });
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var active = manager.ExecuteAsync(InferencePurpose.Chat, "deployment", async _ =>
        {
            await release.Task;
            return true;
        }, CancellationToken.None);
        await Task.Yield();

        var exception = await Assert.ThrowsExactlyAsync<CustomTooManyRequestsException>(
            () => manager.ExecuteAsync(
                InferencePurpose.Chat,
                "deployment",
                _ => Task.FromResult(true),
                CancellationToken.None));

        Assert.AreEqual(CustomTooManyRequestsException.InferenceCapacityExhaustedCode, exception.Code);
        release.SetResult();
        await active;
    }

    [TestMethod]
    public async Task CancelledQueueWaitDoesNotConsumeReleasedCapacity()
    {
        using var manager = CreateManager(new InferenceCapacityOptions
        {
            ChatMaxConcurrentRequests = 1
        });
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var active = manager.ExecuteAsync(InferencePurpose.Chat, "deployment", async _ =>
        {
            entered.SetResult();
            await release.Task;
            return true;
        }, CancellationToken.None);
        await entered.Task;
        using var cancellation = new CancellationTokenSource();

        var cancelled = manager.ExecuteAsync(
            InferencePurpose.Chat,
            "deployment",
            _ => Task.FromResult(true),
            cancellation.Token);
        cancellation.Cancel();
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => cancelled);
        release.SetResult();
        await active;

        Assert.IsTrue(await manager.ExecuteAsync(
            InferencePurpose.Chat,
            "deployment",
            _ => Task.FromResult(true),
            CancellationToken.None));
    }

    [TestMethod]
    public async Task RetriesRateLimitAndCapturesRetryAfter()
    {
        var retryAfter = new InferenceRetryAfterAccessor();
        using var manager = CreateManager(
            new InferenceCapacityOptions
            {
                MaxRetryAttempts = 1,
                RetryBaseDelayMilliseconds = 1
            },
            retryAfter);
        var attempts = 0;

        var result = await manager.ExecuteAsync(
            InferencePurpose.Chat,
            "deployment",
            _ =>
            {
                attempts++;
                if (attempts == 1)
                {
                    retryAfter.Capture("0");
                    throw CreateClientResultException(429);
                }

                return Task.FromResult(true);
            },
            CancellationToken.None);

        Assert.IsTrue(result);
        Assert.AreEqual(2, attempts);
    }

    [TestMethod]
    public async Task RetryAfterStateFlowsBackFromAwaitedPolicyContext()
    {
        var accessor = new InferenceRetryAfterAccessor();
        accessor.BeginAttempt();

        await Task.Run(async () =>
        {
            await Task.Yield();
            accessor.Capture("4");
        });

        Assert.AreEqual(TimeSpan.FromSeconds(4), accessor.Consume());
        Assert.IsNull(accessor.Consume());
    }

    [TestMethod]
    public async Task RetriesTransientServerFailure()
    {
        using var manager = CreateManager(new InferenceCapacityOptions
        {
            MaxRetryAttempts = 1,
            RetryBaseDelayMilliseconds = 1
        });
        var attempts = 0;

        var result = await manager.ExecuteAsync(
            InferencePurpose.Chat,
            "deployment",
            _ =>
            {
                attempts++;
                if (attempts == 1)
                {
                    throw CreateClientResultException(503);
                }

                return Task.FromResult(true);
            },
            CancellationToken.None);

        Assert.IsTrue(result);
        Assert.AreEqual(2, attempts);
    }

    [TestMethod]
    public async Task TerminalRateLimitContainsStableCodeAndDelay()
    {
        var retryAfter = new InferenceRetryAfterAccessor();
        using var manager = CreateManager(
            new InferenceCapacityOptions
            {
                MaxRetryAttempts = 0
            },
            retryAfter);

        var exception = await Assert.ThrowsExactlyAsync<CustomTooManyRequestsException>(
            () => manager.ExecuteAsync<int>(
                InferencePurpose.Chat,
                "deployment",
                _ =>
                {
                    retryAfter.Capture("3");
                    throw CreateClientResultException(429);
                },
                CancellationToken.None));

        Assert.AreEqual(CustomTooManyRequestsException.InferenceCapacityExhaustedCode, exception.Code);
        Assert.AreEqual(TimeSpan.FromSeconds(3), exception.RetryAfter);
    }

    [TestMethod]
    public async Task NonTransientFailureIsNotRetried()
    {
        using var manager = CreateManager(new InferenceCapacityOptions
        {
            MaxRetryAttempts = 2,
            RetryBaseDelayMilliseconds = 1
        });
        var attempts = 0;

        await Assert.ThrowsExactlyAsync<ClientResultException>(
            () => manager.ExecuteAsync<int>(
                InferencePurpose.Chat,
                "deployment",
                _ =>
                {
                    attempts++;
                    throw CreateClientResultException(400);
                },
                CancellationToken.None));

        Assert.AreEqual(1, attempts);
    }

    [TestMethod]
    public async Task ApiHandlerReturnsSafeProblemAndRetryAfterHeader()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOptions();
        var context = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider()
        };
        context.Response.Body = new MemoryStream();

        var handled = await new ApiExceptionHandler().TryHandleAsync(
            context,
            CustomTooManyRequestsException.CreateInferenceCapacity(TimeSpan.FromSeconds(2.1)),
            CancellationToken.None);

        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body, Encoding.UTF8);
        var body = await reader.ReadToEndAsync();
        Assert.IsTrue(handled);
        Assert.AreEqual(StatusCodes.Status429TooManyRequests, context.Response.StatusCode);
        Assert.AreEqual("3", context.Response.Headers.RetryAfter.ToString());
        Assert.Contains(CustomTooManyRequestsException.InferenceCapacityExhaustedCode, body);
        Assert.DoesNotContain("ClientResultException", body);
    }

    [TestMethod]
    public void UiMapsRateLimitToPreservedDraftMessage()
    {
        var exception = new ApiException(
            "request failed",
            429,
            "{}",
            new Dictionary<string, IEnumerable<string>>
            {
                ["Retry-After"] = ["2"]
            },
            null!);

        var message = ApiErrorMessage.For(exception);

        Assert.Contains("Your message was not sent", message);
        Assert.Contains("2 seconds", message);
    }

    private static InferenceCapacityManager CreateManager(
        InferenceCapacityOptions options,
        InferenceRetryAfterAccessor? retryAfter = null)
        => new(
            Options.Create(options),
            retryAfter ?? new InferenceRetryAfterAccessor(),
            NullLogger<InferenceCapacityManager>.Instance);

    private static ClientResultException CreateClientResultException(int status)
        => new(new TestPipelineResponse(status), null);

    private sealed class TestPipelineResponse(int status) : PipelineResponse
    {
        public override int Status { get; } = status;
        public override string ReasonPhrase { get; } = "Test";
        public override Stream? ContentStream { get; set; }
        public override BinaryData Content => BinaryData.Empty;
        protected override PipelineResponseHeaders HeadersCore { get; } = new TestPipelineResponseHeaders();

        public override BinaryData BufferContent(CancellationToken cancellationToken = default)
            => BinaryData.Empty;

        public override ValueTask<BinaryData> BufferContentAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(BinaryData.Empty);

        public override void Dispose()
        {
        }
    }

    private sealed class TestPipelineResponseHeaders : PipelineResponseHeaders
    {
        public override bool TryGetValue(string name, out string? value)
        {
            value = null;
            return false;
        }

        public override bool TryGetValues(string name, out IEnumerable<string>? values)
        {
            values = null;
            return false;
        }

        public override IEnumerator<KeyValuePair<string, string>> GetEnumerator()
            => Enumerable.Empty<KeyValuePair<string, string>>().GetEnumerator();
    }
}

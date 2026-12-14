using System.Globalization;

namespace Goodtocode.AgentStart.Infrastructure.AgentFramework.Inference;

public sealed class InferenceRetryAfterAccessor
{
    private readonly AsyncLocal<AttemptState?> _state = new();

    public void BeginAttempt() => _state.Value = new AttemptState();

    public void Capture(string value)
    {
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            && seconds >= 0)
        {
            var state = _state.Value;
            if (state is not null)
            {
                state.RetryAfter = TimeSpan.FromSeconds(seconds);
            }
            return;
        }

        if (DateTimeOffset.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var retryAt))
        {
            var delay = retryAt - DateTimeOffset.UtcNow;
            var state = _state.Value;
            if (state is not null)
            {
                state.RetryAfter = delay > TimeSpan.Zero ? delay : TimeSpan.Zero;
            }
        }
    }

    public TimeSpan? Consume()
        => _state.Value?.Take();

    private sealed class AttemptState
    {
        public TimeSpan? RetryAfter { get; set; }

        public TimeSpan? Take()
        {
            var value = RetryAfter;
            RetryAfter = null;
            return value;
        }
    }
}

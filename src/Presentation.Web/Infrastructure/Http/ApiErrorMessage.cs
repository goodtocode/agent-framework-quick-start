using System.Globalization;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Goodtocode.AgentStart.Presentation.Web.Infrastructure.Http;

/// <summary>
/// Translates failures from Presentation.Api calls into messages that are safe to show to the user.
/// </summary>
public static class ApiErrorMessage
{
    public static string For(Exception exception) => exception switch
    {
        ApiException { StatusCode: 429 } capacityException
            => BuildInferenceCapacityMessage(capacityException),
        TimeoutRejectedException or TaskCanceledException or TimeoutException
            => "This is taking longer than expected. Please try again in a moment.",
        BrokenCircuitException
            => "The service is temporarily unavailable. Please try again shortly.",
        HttpRequestException
            => "The service could not be reached. Please try again.",
        _ => "Something went wrong. Please try again."
    };

    private static string BuildInferenceCapacityMessage(ApiException exception)
    {
        var retryAfter = exception.Headers
            .FirstOrDefault(header => header.Key.Equals("Retry-After", StringComparison.OrdinalIgnoreCase))
            .Value?
            .FirstOrDefault();

        if (double.TryParse(retryAfter, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            && seconds > 0)
        {
            return $"AgentStart is busy processing other AI requests. Your message was not sent. Please retry in {Math.Ceiling(seconds)} seconds.";
        }

        if (DateTimeOffset.TryParse(
                retryAfter,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var retryAt))
        {
            var delay = Math.Max(1, Math.Ceiling((retryAt - DateTimeOffset.UtcNow).TotalSeconds));
            return $"AgentStart is busy processing other AI requests. Your message was not sent. Please retry in {delay} seconds.";
        }

        return "AgentStart is busy processing other AI requests. Your message was not sent. Please retry shortly.";
    }
}

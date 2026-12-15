namespace Goodtocode.AgentStart.Core.Application.Common.Exceptions;

public class CustomTooManyRequestsException : Exception
{
    public const string InferenceCapacityExhaustedCode = "INFERENCE_CAPACITY_EXHAUSTED";
    private const string SafeInferenceDetail = "AI inference capacity is temporarily exhausted.";

    public string Code { get; }
    public TimeSpan? RetryAfter { get; }

    public CustomTooManyRequestsException()
        : this(string.Empty, string.Empty, null, null)
    {
    }

    public CustomTooManyRequestsException(string message)
        : this(message, string.Empty, null, null)
    {
    }

    public CustomTooManyRequestsException(string message, Exception innerException)
        : this(message, string.Empty, null, innerException)
    {
    }

    public static CustomTooManyRequestsException CreateInferenceCapacity(
        TimeSpan? retryAfter = null,
        Exception? innerException = null)
        => new(
            SafeInferenceDetail,
            InferenceCapacityExhaustedCode,
            retryAfter,
            innerException);

    private CustomTooManyRequestsException(
        string message,
        string code,
        TimeSpan? retryAfter,
        Exception? innerException)
        : base(message, innerException)
    {
        Code = code;
        RetryAfter = retryAfter;
    }
}

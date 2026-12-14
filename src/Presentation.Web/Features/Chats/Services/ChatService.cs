using Goodtocode.AgentStart.Presentation.Web.Infrastructure.Http;
using Goodtocode.AgentStart.Presentation.Web.Features.Chats.Models;
using Goodtocode.AgentStart.Presentation.Web.Library.Auth;

namespace Goodtocode.AgentStart.Presentation.Web.Features.Chats.Services;

public interface IChatService
{
    Task<List<ChatSessionModel>> GetChatSessionsAsync();
    Task<ChatSessionModel?> GetChatSessionAsync(Guid chatSessionId);
    Task<ChatSessionModel> CreateSessionAsync(string firstMessage);
    Task RenameSessionAsync(Guid chatSessionId, string newTitle);
    Task<ChatMessageModel> SendMessageAsync(Guid chatSessionId, string newMessage);
    Task<ChatJourneyStepModel> GetJourneyStepAsync(Guid chatSessionId);
}

public class ChatService(BackendApiClient client, IClaimsReader userInfo) : ApiService, IChatService
{
    private readonly BackendApiClient _apiClient = client;
    private readonly IClaimsReader _UserContext = userInfo;

    public async Task<List<ChatSessionModel>> GetChatSessionsAsync()
    {
        var response = await HandleApiException(() => _apiClient.GetMyChatSessionsPaginatedAsync(
            DateTime.UtcNow.AddDays(-30),
            DateTime.UtcNow,
            1,
            20
        ));

        return ChatSessionModel.Create(response.Items);
    }

    public async Task<ChatSessionModel?> GetChatSessionAsync(Guid chatSessionId)
    {
        var response = await HandleApiExceptionOrDefault(() => _apiClient.GetMyChatSessionAsync(
            chatSessionId));

        return response is null ? null : ChatSessionModel.Create(response);
    }

    public async Task<ChatSessionModel> CreateSessionAsync(string firstMessage)
    {
        var idempotencyKey = Guid.NewGuid().ToString("N");
        var command = new CreateMyChatSessionCommand
        {
            Title = firstMessage[..(firstMessage.Length >= 25 ? 25 : firstMessage.Length)]
        };

        using var _ = _apiClient.UseIdempotencyKey(idempotencyKey);
        var response = await HandleApiException(() => _apiClient.CreateMyChatSessionAsync(command));

        return ChatSessionModel.Create(response);
    }

    public async Task RenameSessionAsync(Guid chatSessionId, string newTitle)
    {
        using var _ = _apiClient.UseIdempotencyKey(Guid.NewGuid().ToString("N"));
        await HandleApiExceptionIgnoreNotFound(() => _apiClient.PatchMyChatSessionAsync(chatSessionId, new PatchMyChatSessionCommand { Id = chatSessionId, Title = newTitle }));
    }

    public async Task<ChatMessageModel> SendMessageAsync(Guid chatSessionId, string newMessage)
    {
        var idempotencyKey = Guid.NewGuid().ToString("N");
        var command = new CreateMyChatMessageCommand
        {
            ChatSessionId = chatSessionId,
            Message = newMessage
        };

        using var _ = _apiClient.UseIdempotencyKey(idempotencyKey);
        var response = await HandleApiException(() => _apiClient.CreateMyChatMessageAsync(command));

        return ChatMessageModel.Create(response);
    }

    public async Task<ChatJourneyStepModel> GetJourneyStepAsync(Guid chatSessionId)
    {
        var response = await HandleApiExceptionOrDefault(() => _apiClient.GetMyChatSessionJourneyStepAsync(
            chatSessionId));

        return ChatJourneyStepModel.Create(response);
    }
}
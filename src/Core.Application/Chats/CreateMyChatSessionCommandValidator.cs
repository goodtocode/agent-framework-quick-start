namespace Goodtocode.AgentStart.Core.Application.Chats;

public class CreateMyChatSessionCommandValidator : SecuredValidator<CreateMyChatSessionCommand>
{
    public CreateMyChatSessionCommandValidator()
    {
        RuleFor(x => x.Message)
            .NotEmpty("A title or message is required")
            .When(x => string.IsNullOrWhiteSpace(x.Title));
    }
}
using FluentValidation;

namespace InterviewBackend.Nijex;

/// <summary>
/// FluentValidation rules for ChatFollowUpDto.
/// </summary>
public class ChatFollowUpDtoValidate : AbstractValidator<ChatFollowUpDto>
{
    public ChatFollowUpDtoValidate()
    {
        RuleFor(x => x.message)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Message cannot be empty.");
    }
}

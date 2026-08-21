using FluentValidation;

namespace InterviewBackend.Nijex;

/// <summary>
/// FluentValidation rules for ProblemAnalyzeDto.
/// </summary>
public class ProblemAnalyzeDtoValidate : AbstractValidator<ProblemAnalyzeDto>
{
    public ProblemAnalyzeDtoValidate()
    {
        RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.image_base64) || !string.IsNullOrWhiteSpace(x.additional_instructions) || !string.IsNullOrWhiteSpace(x.message))
            .WithMessage("Either an image screenshot or a question/problem text must be provided.");
    }
}

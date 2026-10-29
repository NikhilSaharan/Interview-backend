using FluentValidation;

namespace InterviewBackend.Nijex;

/// <summary>
/// FluentValidation rules for DocumentUploadDto.
/// </summary>
public class DocumentUploadDtoValidate : AbstractValidator<DocumentUploadDto>
{
    public DocumentUploadDtoValidate()
    {
        RuleFor(x => x.file_name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("File name cannot be empty.");

        RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.text_content) || !string.IsNullOrWhiteSpace(x.file_base64) || !string.IsNullOrWhiteSpace(x.message))
            .WithMessage("Document must have text content, file base64 data, or an accompanying message.");
    }
}

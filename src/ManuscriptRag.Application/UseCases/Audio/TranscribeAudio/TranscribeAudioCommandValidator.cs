using FluentValidation;

namespace ManuscriptRag.Application.UseCases.Audio.TranscribeAudio;

public class TranscribeAudioCommandValidator : AbstractValidator<TranscribeAudioCommand>
{
    public TranscribeAudioCommandValidator()
    {
        RuleFor(x => x.FileName)
            .NotEmpty().WithMessage("File name is required.");

        RuleFor(x => x.MimeType)
            .NotEmpty().WithMessage("MIME type is required.")
            .Must(m => m.StartsWith("audio/") || m == "video/mp4" || m == "video/webm" || m == "video/ogg")
            .WithMessage("Unsupported media type. Allowed: audio/*, video/mp4, video/webm, video/ogg.");

        RuleFor(x => x.AudioStream)
            .NotNull().WithMessage("Audio stream is required.");

        RuleFor(x => x.TopK)
            .InclusiveBetween(1, 20).WithMessage("TopK must be between 1 and 20.");
    }
}

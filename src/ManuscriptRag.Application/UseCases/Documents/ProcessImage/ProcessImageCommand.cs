using ManuscriptRag.Application.Common.Interfaces;

namespace ManuscriptRag.Application.UseCases.Documents.ProcessImage;

public record ProcessImageCommand(
    string FileName,
    string MimeType,
    byte[] FileContent,
    int? MaxFileSizeBytes = null
) : ICommand<ProcessImageResult>;

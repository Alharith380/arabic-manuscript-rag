using System.Text.Json.Serialization;
using ManuscriptRag.Application.Common.Interfaces;

namespace ManuscriptRag.Application.UseCases.Audio.TranscribeAudio;

public record TranscribeAudioCommand(
    string FileName,
    string MimeType,
    [property: JsonIgnore] Stream AudioStream,
    bool SearchAfterTranscription = true,
    int TopK = 5
) : ICommand<TranscribeAudioResult>;
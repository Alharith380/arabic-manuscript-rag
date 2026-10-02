using ManuscriptRag.Application.Common.Interfaces;
using ManuscriptRag.Domain.Entities;
using ManuscriptRag.Domain.Interfaces.Repositories;
using ManuscriptRag.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace ManuscriptRag.Application.UseCases.Audio.TranscribeAudio;

public class TranscribeAudioCommandHandler
    : ICommandHandler<TranscribeAudioCommand, TranscribeAudioResult>
{
    private readonly IAudioTranscriptionService _transcriptionService;
    private readonly IEmbeddingService _embeddingService;
    private readonly IVectorStoreService _vectorStore;
    private readonly ITranscriptRepository _transcriptRepo;
    private readonly ILogger<TranscribeAudioCommandHandler> _logger;

    public TranscribeAudioCommandHandler(
        IAudioTranscriptionService transcriptionService,
        IEmbeddingService embeddingService,
        IVectorStoreService vectorStore,
        ITranscriptRepository transcriptRepo,
        ILogger<TranscribeAudioCommandHandler> logger)
    {
        _transcriptionService = transcriptionService;
        _embeddingService = embeddingService;
        _vectorStore = vectorStore;
        _transcriptRepo = transcriptRepo;
        _logger = logger;
    }

    public async Task<TranscribeAudioResult> Handle(
        TranscribeAudioCommand cmd,
        CancellationToken ct)
    {
        _logger.LogInformation(
            "Transcribing audio file {FileName}", cmd.FileName);

        var transcription = await _transcriptionService.TranscribeAsync(
            cmd.AudioStream, cmd.FileName, cmd.MimeType, ct);

        if (string.IsNullOrWhiteSpace(transcription.Text))
        {
            _logger.LogWarning("Transcription returned empty text for {FileName}", cmd.FileName);
            return new TranscribeAudioResult(transcription.Text, transcription.Language);
        }

        var transcript = Transcript.Create(
            cmd.FileName,
            cmd.MimeType,
            transcription.Text,
            transcription.Language,
            transcription.DurationSeconds);
        await _transcriptRepo.SaveAsync(transcript, ct);
        _logger.LogInformation(
            "Persisted transcript {TranscriptId} for {FileName}",
            transcript.Id, cmd.FileName);

        if (!cmd.SearchAfterTranscription)
        {
            return new TranscribeAudioResult(transcription.Text, transcription.Language);
        }

        _logger.LogInformation(
            "Searching vector store with transcribed text ({Length} chars)",
            transcription.Text.Length);

        var embedding = await _embeddingService.GenerateEmbeddingAsync(transcription.Text, ct);
        var searchResults = await _vectorStore.SearchAsync(embedding, cmd.TopK, ct);

        var resultDtos = searchResults.Select(r => new SearchResultDto
        {
            DocumentName = r.DocumentName,
            PageNumber = r.PageNumber,
            ChunkIndex = r.ChunkIndex,
            Score = r.Score,
            Text = r.Text
        }).ToList();

        return new TranscribeAudioResult(
            transcription.Text,
            transcription.Language,
            resultDtos);
    }
}
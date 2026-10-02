namespace ManuscriptRag.Domain.ValueObjects;

public record ProcessingStatus
{
    public bool IsProcessing { get; init; }
    public bool IsCompleted { get; init; }
    public bool IsFailed { get; init; }
    public string? ErrorMessage { get; init; }

    public static ProcessingStatus Idle => new();
    public static ProcessingStatus Processing => new() { IsProcessing = true };
    public static ProcessingStatus Completed => new() { IsCompleted = true };

    public static ProcessingStatus Failed(string error) => new()
    {
        IsFailed = true,
        ErrorMessage = error
    };
}

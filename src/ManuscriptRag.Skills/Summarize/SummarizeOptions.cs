namespace ManuscriptRag.Skills.Summarize;

public class SummarizeOptions
{
    public string Language { get; set; } = "ar";
    public int MaxLength { get; set; } = 500;
    public string Style { get; set; } = "concise";
}

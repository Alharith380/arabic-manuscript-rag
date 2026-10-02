namespace ManuscriptRag.Skills.Classify;

public class ClassifyOptions
{
    public List<string> Categories { get; set; } = new()
    {
        "Historical",
        "Religious",
        "Literary",
        "Scientific",
        "Administrative",
        "Personal"
    };
    public string Language { get; set; } = "ar";
}

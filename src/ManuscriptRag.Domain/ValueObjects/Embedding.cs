namespace ManuscriptRag.Domain.ValueObjects;

public record Embedding(float[] Values)
{
    public int Dimension => Values.Length;

    public float CosineSimilarity(Embedding other)
    {
        if (Values.Length != other.Values.Length)
            throw new ArgumentException("Embedding dimensions must match");

        float dot = 0f;
        float normA = 0f;
        float normB = 0f;

        for (int i = 0; i < Values.Length; i++)
        {
            dot += Values[i] * other.Values[i];
            normA += Values[i] * Values[i];
            normB += other.Values[i] * other.Values[i];
        }

        return (normA == 0 || normB == 0) ? 0 : dot / (MathF.Sqrt(normA) * MathF.Sqrt(normB));
    }
}

namespace ApiRag.Configuration;

public sealed class RagOptions
{
    public const string SectionName = "Rag";

    public string ModeloLlm { get; set; } = "gemini-3.5-flash";
    public string ModeloEmbedding { get; set; } = "gemini-embedding-2";
    public double PrecoInputPorMilhao { get; set; } = 0.075;
    public double PrecoOutputPorMilhao { get; set; } = 0.30;
    public int ChunkSize { get; set; } = 1000;
    public int ChunkOverlap { get; set; } = 100;
    public int EmbeddingBatchSize { get; set; } = 60;
    public double PausaEntreLotesSegundos { get; set; } = 60.0;
    public string VectorStorePath { get; set; } = "../chroma_db";
    public string CollectionName { get; set; } = "base_conhecimento";
}
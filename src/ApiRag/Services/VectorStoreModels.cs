namespace ApiRag.Services;

public sealed class VectorRecord
{
    public string Id { get; set; } = string.Empty;
    public string Document { get; set; } = string.Empty;
    public float[] Embedding { get; set; } = [];
    public string Origem { get; set; } = string.Empty;
    public int Chunk { get; set; }
}

public sealed class VectorSearchHit
{
    public string Id { get; set; } = string.Empty;
    public string Document { get; set; } = string.Empty;
    public string Origem { get; set; } = string.Empty;
    public int Chunk { get; set; }
    public double Distance { get; set; }
}
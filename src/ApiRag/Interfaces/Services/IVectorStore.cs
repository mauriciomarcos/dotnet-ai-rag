using ApiRag.Services;

namespace ApiRag.Interfaces.Services;

public interface IVectorStore
{
    Task UpsertAsync(IEnumerable<VectorRecord> records, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VectorSearchHit>> QueryAsync(float[] queryEmbedding, int topK, CancellationToken cancellationToken = default);
    Task<int> ClearAsync(CancellationToken cancellationToken = default);

    int Count { get; }
}
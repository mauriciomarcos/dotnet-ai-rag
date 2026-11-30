using ApiRag.Configuration;
using ApiRag.Interfaces.Services;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using System.Text.Json;

namespace ApiRag.Services;

/// <summary>
/// Store vetorial local persistente (equivalente didático ao ChromaDB PersistentClient com distância de cosseno).
/// </summary>
public sealed class PersistentVectorStore : IVectorStore
{
    private readonly string _filePath;
    private readonly ConcurrentDictionary<string, VectorRecord> _records = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = false };

    public PersistentVectorStore(IOptions<RagOptions> options, IHostEnvironment env)
    {
        var configured = options.Value.VectorStorePath;

        var root = Path.IsPathRooted(configured)
            ? configured
            : Path.GetFullPath(Path.Combine(env.ContentRootPath, configured));

        Directory.CreateDirectory(root);

        _filePath = Path.Combine(root, $"{options.Value.CollectionName}.json");
        LoadFromDisk();
    }

    public int Count => _records.Count;

    public async Task UpsertAsync(IEnumerable<VectorRecord> records, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken); // Aguarda a liberação do semáforo para garantir que apenas uma operação de gravação ocorra por vez.

        try
        {
            foreach (var record in records)
                _records[record.Id] = record;

            await PersistAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task<IReadOnlyList<VectorSearchHit>> QueryAsync(float[] queryEmbedding, int topK, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_records.IsEmpty || topK <= 0)
            return Task.FromResult<IReadOnlyList<VectorSearchHit>>([]);

        var hits = _records.Values
            .Select(r => new VectorSearchHit
            {
                Id = r.Id,
                Document = r.Document,
                Origem = r.Origem,
                Chunk = r.Chunk,
                Distance = CosineDistance(queryEmbedding, r.Embedding)
            })
            .OrderBy(h => h.Distance)
            .Take(topK)
            .ToList();

        return Task.FromResult<IReadOnlyList<VectorSearchHit>>(hits);
    }

    public async Task<int> ClearAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var removidos = _records.Count;
            _records.Clear();
            await PersistAsync(cancellationToken);
            return removidos;
        }
        finally
        {
            _gate.Release();
        }
    }

    private void LoadFromDisk()
    {
        if (!File.Exists(_filePath))
            return;

        var json = File.ReadAllText(_filePath);

        var items = JsonSerializer.Deserialize<List<VectorRecord>>(json, _jsonOptions) ?? [];
        foreach (var item in items)
            _records[item.Id] = item;
    }

    private async Task PersistAsync(CancellationToken cancellationToken)
    {
        var snapshot = _records.Values.ToList(); // Cria uma cópia dos registros atuais para evitar problemas de concorrência durante a serialização.
        var json = JsonSerializer.Serialize(snapshot, _jsonOptions); // Serializa os registros em JSON.

        // Grava o JSON no arquivo de forma assíncrona, respeitando o token de cancelamento.
        // Esse arquivo é sobrescrito a cada atualização, garantindo que o estado persistente reflita os dados mais recentes.
        // Simulando a persistência de um banco de dados vetorial, como o ChromaDB PersistentClient, mas de forma simplificada e local.
        await File.WriteAllTextAsync(_filePath, json, cancellationToken);
    }

    private static double CosineDistance(float[] a, float[] b)
    {
        if (a.Length == 0 || b.Length == 0 || a.Length != b.Length)
            return 1.0;

        double dot = 0;
        double normA = 0;
        double normB = 0;

        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        if (normA == 0 || normB == 0)
            return 1.0;

        var similarity = dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
        similarity = Math.Clamp(similarity, -1.0, 1.0);

        return 1.0 - similarity;
    }
}
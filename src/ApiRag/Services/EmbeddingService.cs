using ApiRag.Configuration;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace ApiRag.Services;

public interface IEmbeddingService
{
    Task<IReadOnlyList<float[]>> GerarEmbeddingsAsync(IReadOnlyList<string> textos, double? pausaSegundos = null, CancellationToken cancellationToken = default);
}

public sealed class EmbeddingService : IEmbeddingService
{
    private readonly IEmbeddingGenerator<string, Embedding<float>> _embeddingGenerator;
    private readonly IOptions<RagOptions> _options;
    private readonly ILogger<EmbeddingService> _logger;
    private readonly RagOptions _ragOptions;

    public EmbeddingService(IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator, IOptions<RagOptions> options, ILogger<EmbeddingService> logger)
    {
        _embeddingGenerator = embeddingGenerator;
        _options = options;
        _logger = logger;
        _ragOptions = options.Value;
    }

    public async Task<IReadOnlyList<float[]>> GerarEmbeddingsAsync(IReadOnlyList<string> textos, double? pausaSegundos = null, CancellationToken cancellationToken = default)
    {
        if (textos.Count == 0)
            return [];

        var batchSize = Math.Max(1, _ragOptions.EmbeddingBatchSize);
        var pausa = pausaSegundos ?? _ragOptions.PausaEntreLotesSegundos;

        var todos = new List<float[]>(textos.Count);
        var totalLotes = (textos.Count + batchSize - 1) / batchSize;

        for (var i = 0; i < textos.Count; i += batchSize)
        {
            var lote = textos.Skip(i).Take(batchSize).ToList();
            var indice = (i / batchSize) + 1;
            var embeddings = await GerarComRetryAsync(lote, indice, totalLotes, cancellationToken);

            todos.AddRange(embeddings);

            if (i + batchSize < textos.Count && pausa > 0)
                await Task.Delay(TimeSpan.FromSeconds(pausa), cancellationToken);
        }

        return todos;
    }

    private async Task<IReadOnlyList<float[]>> GerarComRetryAsync(IReadOnlyList<string> lote, int indiceLote, int totalLotes, CancellationToken cancellationToken)
    {
        const int maxTentativas = 5;

        for (var tentativa = 0; tentativa < maxTentativas; tentativa++)
        {
            try
            {
                var resultado = await _embeddingGenerator.GenerateAsync(lote, cancellationToken: cancellationToken);
                return [.. resultado.Select(e => e.Vector.ToArray())];
            }
            catch (Exception ex) when (EhRateLimit(ex) && tentativa < maxTentativas - 1)
            {
                var espera = 10 + (tentativa * 5);
                _logger.LogWarning("Limite atingido (429). Aguardando {Espera}s (Lote {Indice}/{Total})...", espera, indiceLote, totalLotes);

                await Task.Delay(TimeSpan.FromSeconds(espera), cancellationToken);
            }
        }

        throw new InvalidOperationException($"Falha ao gerar embeddings para o lote {indiceLote} após {maxTentativas} tentativas.");
    }

    private static bool EhRateLimit(Exception ex)
    {
        var texto = ex.ToString();

        return texto.Contains("429", StringComparison.OrdinalIgnoreCase) || texto.Contains("RESOURCE_EXHAUSTED", StringComparison.OrdinalIgnoreCase);
    }
}
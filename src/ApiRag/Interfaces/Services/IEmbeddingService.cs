namespace ApiRag.Interfaces.Services;

public interface IEmbeddingService
{
    Task<IReadOnlyList<float[]>> GerarEmbeddingsAsync(IReadOnlyList<string> textos, double? pausaSegundos = null, CancellationToken cancellationToken = default);
}
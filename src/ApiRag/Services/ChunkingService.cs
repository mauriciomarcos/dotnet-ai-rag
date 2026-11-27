using ApiRag.Configuration;
using Microsoft.Extensions.Options;

namespace ApiRag.Services;

public interface IChunkingService
{
    IReadOnlyList<string> FazerChunking(string texto, int? chunkSize = null, int? overlap = null);
}

public sealed class ChunkingService(IOptions<RagOptions> options) : IChunkingService
{
    private readonly RagOptions _options = options.Value;

    public IReadOnlyList<string> FazerChunking(string texto, int? chunkSize = null, int? overlap = null)
    {
        var size = chunkSize ?? _options.ChunkSize; // Tamanho do chunk em caracteres
        var ov = overlap ?? _options.ChunkOverlap;  // Sobreposição entre chunks em caracteres (Overlap)

        if (string.IsNullOrWhiteSpace(texto) || size <= 0)        
            return [];
        
        if (ov >= size)        
            ov = Math.Max(0, size / 10);
        
        var chunks = new List<string>();
        var inicio = 0;

        while (inicio < texto.Length)
        {
            var fim = Math.Min(inicio + size, texto.Length);

            chunks.Add(texto[inicio..fim]);

            if (fim >= texto.Length)            
                break;
            
            inicio += size - ov;
        }

        return chunks;
    }
}
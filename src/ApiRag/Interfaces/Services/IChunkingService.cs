namespace ApiRag.Interfaces.Services;

public interface IChunkingService
{
    IReadOnlyList<string> FazerChunking(string texto, int? chunkSize = null, int? overlap = null);
}
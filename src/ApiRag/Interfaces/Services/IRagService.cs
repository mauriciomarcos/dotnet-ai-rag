using ApiRag.Models;

namespace ApiRag.Interfaces.Services;

public interface IRagService
{
    Task<int> IngerirDocumentoAsync(string documentoId, string conteudo, CancellationToken cancellationToken = default);
    Task<RespostaRag> ConsultarAsync(string pergunta, int topK, CancellationToken cancellationToken = default);
    Task<int> ResetarBaseAsync(CancellationToken cancellationToken = default);
}
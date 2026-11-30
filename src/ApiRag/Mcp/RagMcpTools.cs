using System.ComponentModel;
using System.Text.Json;
using ApiRag.Interfaces.Services;
using ModelContextProtocol.Server;

namespace ApiRag.Mcp;

[McpServerToolType]
public sealed class RagMcpTools(IRagService ragService)
{
    [McpServerTool, Description("Indexa um documento textual na base vetorial corporativa.")]
    public async Task<string> IngerirDocumento(
        [Description("Identificador do documento")] string documentoId,
        [Description("Conteúdo completo a indexar")] string conteudo,
        CancellationToken cancellationToken = default)
    {
        var chunks = await ragService.IngerirDocumentoAsync(documentoId, conteudo, cancellationToken);
        return chunks == 0
            ? "Texto vazio ou inválido para processamento."
            : $"Documento processado com sucesso! documento_id={documentoId}; chunks_salvos={chunks}";
    }

    [McpServerTool, Description("Consulta a base de conhecimento com RAG (grounding + resposta + métricas).")]
    public async Task<string> ConsultarBase(
        [Description("Pergunta em linguagem natural")] string pergunta,
        [Description("Quantidade de trechos relevantes a recuperar (top_k)")] int topK = 3,
        CancellationToken cancellationToken = default)
    {
        var resultado = await ragService.ConsultarAsync(pergunta, topK, cancellationToken);
        return JsonSerializer.Serialize(resultado);
    }
}
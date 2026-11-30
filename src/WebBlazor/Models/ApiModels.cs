using System.Text.Json;
using System.Text.Json.Serialization;

namespace WebBlazor.Models;

public sealed class HealthResponse
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;
}

public sealed class IngestaoRequest
{
    [JsonPropertyName("documento_id")]
    public string DocumentoId { get; set; } = string.Empty;

    [JsonPropertyName("conteudo")]
    public string Conteudo { get; set; } = string.Empty;
}

public sealed class RespostaIngestao
{
    [JsonPropertyName("mensagem")]
    public string Mensagem { get; set; } = string.Empty;

    [JsonPropertyName("documento_id")]
    public string DocumentoId { get; set; } = string.Empty;

    [JsonPropertyName("chunks_salvos")]
    public int ChunksSalvos { get; set; }
}

public sealed class PerguntaRequest
{
    [JsonPropertyName("pergunta")]
    public string Pergunta { get; set; } = string.Empty;

    [JsonPropertyName("top_k")]
    public int TopK { get; set; } = 3;
}

public sealed class RespostaRag
{
    [JsonPropertyName("pergunta")]
    public string Pergunta { get; set; } = string.Empty;

    [JsonPropertyName("resposta")]
    public string Resposta { get; set; } = string.Empty;

    [JsonPropertyName("fontes_consultadas")]
    public List<string> FontesConsultadas { get; set; } = [];

    [JsonPropertyName("metricas")]
    public JsonElement Metricas { get; set; }
}

public sealed class RespostaReset
{
    [JsonPropertyName("mensagem")]
    public string Mensagem { get; set; } = string.Empty;

    [JsonPropertyName("registros_removidos")]
    public int RegistrosRemovidos { get; set; }
}

public sealed class ApiError
{
    [JsonPropertyName("detail")]
    public string? Detail { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }
}

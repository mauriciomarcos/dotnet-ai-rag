using System.Text.Json.Serialization;

namespace ApiRag.Models;

public sealed class RespostaIngestao
{
    [JsonPropertyName("mensagem")]
    public string Mensagem { get; set; } = string.Empty;

    [JsonPropertyName("documento_id")]
    public string DocumentoId { get; set; } = string.Empty;

    [JsonPropertyName("chunks_salvos")]
    public int ChunksSalvos { get; set; }
}
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace ApiRag.Models;

public sealed class RespostaRag
{
    [JsonPropertyName("pergunta")]
    public string Pergunta { get; set; } = string.Empty;

    [JsonPropertyName("resposta")]
    public string Resposta { get; set; } = string.Empty;

    [JsonPropertyName("fontes_consultadas")]
    public List<string> FontesConsultadas { get; set; } = [];

    [JsonPropertyName("metricas")]
    public JsonObject Metricas { get; set; } = new();
}
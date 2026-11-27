using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ApiRag.Models;

public sealed class PerguntaRequest
{
    [Required]
    [JsonPropertyName("pergunta")]
    public string Pergunta { get; set; } = string.Empty;

    [JsonPropertyName("top_k")]
    [Range(1, 50)]
    public int TopK { get; set; } = 3;
}
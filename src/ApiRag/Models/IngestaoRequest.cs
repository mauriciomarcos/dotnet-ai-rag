using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ApiRag.Models;

public sealed class IngestaoRequest
{
    [Required]
    [JsonPropertyName("documento_id")]
    public string DocumentoId { get; set; } = string.Empty;

    [Required]
    [JsonPropertyName("conteudo")]
    public string Conteudo { get; set; } = string.Empty;
}
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using WebBlazor.Models;

namespace WebBlazor.Services;

public sealed class RagApiClient(HttpClient http, ILogger<RagApiClient> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<HealthResponse> GetHealthAsync(CancellationToken cancellationToken = default)
    {
        return await http.GetFromJsonAsync<HealthResponse>("health", JsonOptions, cancellationToken)
               ?? new HealthResponse { Status = "desconhecido" };
    }

    public async Task<RespostaIngestao> IngerirTextoAsync(
        IngestaoRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync("ingest", request, JsonOptions, cancellationToken);
        return await ReadOrThrowAsync<RespostaIngestao>(response, cancellationToken);
    }

    public async Task<RespostaIngestao> IngerirArquivoAsync(
        Stream arquivo,
        string nomeArquivo,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        using var content = new MultipartFormDataContent();
        var streamContent = new StreamContent(arquivo);
        streamContent.Headers.ContentType = new MediaTypeHeaderValue(
            string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);
        content.Add(streamContent, "arquivo", nomeArquivo);

        using var response = await http.PostAsync("ingest/arquivo", content, cancellationToken);
        return await ReadOrThrowAsync<RespostaIngestao>(response, cancellationToken);
    }

    public async Task<RespostaRag> ConsultarAsync(
        PerguntaRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync("query", request, JsonOptions, cancellationToken);
        return await ReadOrThrowAsync<RespostaRag>(response, cancellationToken);
    }

    public async Task<RespostaReset> ResetarBaseAsync(CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsync("reset", content: null, cancellationToken);
        return await ReadOrThrowAsync<RespostaReset>(response, cancellationToken);
    }

    private async Task<T> ReadOrThrowAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            var payload = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
            if (payload is null)
            {
                throw new InvalidOperationException("A API retornou um corpo vazio.");
            }

            return payload;
        }

        var raw = await response.Content.ReadAsStringAsync(cancellationToken);
        logger.LogWarning("Falha HTTP {Status}: {Body}", (int)response.StatusCode, raw);

        string mensagem;
        try
        {
            var erro = JsonSerializer.Deserialize<ApiError>(raw, JsonOptions);
            mensagem = erro?.Detail ?? erro?.Title ?? raw;
        }
        catch
        {
            mensagem = string.IsNullOrWhiteSpace(raw)
                ? $"Erro HTTP {(int)response.StatusCode}"
                : raw;
        }

        throw new HttpRequestException(mensagem, null, response.StatusCode);
    }
}

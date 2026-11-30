using ApiRag.Configuration;
using ApiRag.Interfaces.Services;
using ApiRag.Mcp;
using ApiRag.Models;
using ApiRag.Services;
using DotNetEnv;
using Google.GenAI;
using Microsoft.Extensions.AI;

LoadEnvFiles();

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<RagOptions>(builder.Configuration.GetSection(RagOptions.SectionName));
builder.Services.AddOpenApi();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var ragOptions = builder.Configuration.GetSection(RagOptions.SectionName).Get<RagOptions>() ?? new RagOptions();

var apiKey = ResolveApiKey(builder.Configuration);
if (string.IsNullOrWhiteSpace(apiKey))
    throw new InvalidOperationException("Defina GEMINI_API_KEY ou GOOGLE_GENAI_API_KEY no ambiente, .env ou User Secrets.");

var modeloLlm = builder.Configuration["GOOGLE_GENAI_MODEL"]
                ?? Environment.GetEnvironmentVariable("GOOGLE_GENAI_MODEL")
                ?? ragOptions.ModeloLlm;

var modeloEmbedding = builder.Configuration["GOOGLE_EMBEDDING_MODEL"]
                      ?? Environment.GetEnvironmentVariable("GOOGLE_EMBEDDING_MODEL")
                      ?? Environment.GetEnvironmentVariable("GEMINI_EMBEDDING_MODEL")
                      ?? ragOptions.ModeloEmbedding;

builder.Services.AddSingleton(_ => new Client(vertexAI: false, apiKey: apiKey));

builder.Services.AddSingleton<IChatClient>(sp =>
{
    var client = sp.GetRequiredService<Client>();
    return client.AsIChatClient(modeloLlm);
});

builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(sp =>
{
    var client = sp.GetRequiredService<Client>();
    return client.AsIEmbeddingGenerator(modeloEmbedding);
});

builder.Services.AddSingleton<IDocumentExtractionService, DocumentExtractionService>();
builder.Services.AddSingleton<IChunkingService, ChunkingService>();
builder.Services.AddSingleton<IEmbeddingService, EmbeddingService>();
builder.Services.AddSingleton<IVectorStore, PersistentVectorStore>();
builder.Services.AddSingleton<IRagService, RagService>();

builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .WithTools<RagMcpTools>();

var app = builder.Build();
if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseCors();

#region | Rotas Endpoint |

app.MapGet("/health", () => Results.Ok(new { status = "online" }))
    .WithTags("Monitoramento")
    .WithSummary("Verifica a integridade do serviço");

app.MapPost("/ingest", async (IngestaoRequest dados, IRagService ragService, CancellationToken ct) =>
{
    try
    {
        var totalChunks = await ragService.IngerirDocumentoAsync(dados.DocumentoId, dados.Conteudo, ct);
        if (totalChunks == 0)
            return Results.BadRequest(new { detail = "Texto vazio ou inválido para processamento." });

        return Results.Created("/ingest", new RespostaIngestao
        {
            Mensagem = "Documento processado com sucesso!",
            DocumentoId = dados.DocumentoId,
            ChunksSalvos = totalChunks
        });
    }
    catch (Exception ex)
    {
        return Results.Problem(detail: $"Erro interno durante a ingestão: {ex.Message}", statusCode: StatusCodes.Status500InternalServerError);
    }
})
    .WithTags("Ingestão")
    .WithSummary("Indexa conteúdo textual direto no banco vetorial");

app.MapPost("/ingest/arquivo", async (IFormFile arquivo, IDocumentExtractionService extraction, IRagService ragService, CancellationToken ct) =>
{
    var nomeArquivo = string.IsNullOrWhiteSpace(arquivo.FileName) ? "documento_sem_nome" : arquivo.FileName;
    var extensao = Path.GetExtension(nomeArquivo).TrimStart('.').ToLowerInvariant();

    if (extensao is not ("pdf" or "txt"))    
        return Results.BadRequest(new { detail = $"Formato '.{extensao}' não suportado. Envie apenas arquivos com extensão .PDF ou .TXT." });
    
    try
    {
        await using var stream = arquivo.OpenReadStream();
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms, ct);

        var texto = extraction.ExtrairTexto(nomeArquivo, ms.ToArray());

        if (string.IsNullOrWhiteSpace(texto))        
            return Results.BadRequest(new { detail = "Não foi possível extrair texto legível do arquivo ou o arquivo está vazio." });        

        var totalChunks = await ragService.IngerirDocumentoAsync(nomeArquivo, texto, ct);
        return Results.Created("/ingest/arquivo", new RespostaIngestao
        {
            Mensagem = "Arquivo processado e indexado com sucesso!",
            DocumentoId = nomeArquivo,
            ChunksSalvos = totalChunks
        });
    }
    catch (Exception ex)
    {
        return Results.Problem(detail: $"Erro ao processar e indexar o arquivo: {ex.Message}", statusCode: StatusCodes.Status500InternalServerError);
    }
})
    .DisableAntiforgery()
    .WithTags("Ingestão")
    .WithSummary("Extrai e indexa documentos físicos (.pdf ou .txt)");

app.MapPost("/query", async (PerguntaRequest dados, IRagService ragService, CancellationToken ct) =>
{
    try
    {
        var resultado = await ragService.ConsultarAsync(dados.Pergunta, dados.TopK, ct);
        return Results.Ok(resultado);
    }
    catch (Exception ex)
    {
        return Results.Problem(detail: $"Erro interno durante a consulta RAG: {ex.Message}", statusCode: StatusCodes.Status500InternalServerError);
    }
})
    .WithTags("Consulta")
    .WithSummary("Realiza pergunta com contexto ancorado e telemetria completa");

app.MapPost("/reset", async (IRagService ragService, CancellationToken ct) =>
{
    try
    {
        var removidos = await ragService.ResetarBaseAsync(ct);
        return Results.Ok(new
        {
            mensagem = "Base vetorial resetada com sucesso!",
            registros_removidos = removidos
        });
    }
    catch (Exception ex)
    {
        return Results.Problem(
            detail: $"Erro interno ao resetar a base: {ex.Message}",
            statusCode: StatusCodes.Status500InternalServerError);
    }
})
    .WithTags("Administração")
    .WithSummary("Remove todos os registros da base vetorial");
#endregion

app.MapMcp("/mcp");
app.Run();

#region | Métodos Configurações |

static void LoadEnvFiles()
{
    var candidates = new[]
    {
        Path.Combine(Directory.GetCurrentDirectory(), ".env"),
        Path.Combine(AppContext.BaseDirectory, ".env"),
        Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", ".env"),
        Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "..", ".env")
    };

    foreach (var path in candidates.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase))
    {
        if (File.Exists(path))
        {
            Env.Load(path);
            break;
        }
    }
}

static string? ResolveApiKey(IConfiguration configuration)
{
    return configuration["GEMINI_API_KEY"]
           ?? configuration["GOOGLE_GENAI_API_KEY"]
           ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY")
           ?? Environment.GetEnvironmentVariable("GOOGLE_GENAI_API_KEY")
           ?? Environment.GetEnvironmentVariable("GOOGLE_API_KEY");
}

#endregion
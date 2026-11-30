using ApiRag.Configuration;
using ApiRag.Interfaces.Services;
using ApiRag.Models;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Text.Json.Nodes;

namespace ApiRag.Services;

public sealed class RagService : IRagService
{

    private readonly IChunkingService _chunkingService;
    private readonly IEmbeddingService _embeddingService;
    private readonly IVectorStore _vectorStore;
    private readonly IChatClient _chatClient;
    private readonly IOptions<RagOptions> _ragOptions;
    private readonly ILogger<RagService> _logger;

    private readonly RagOptions _options;

    private const string InstrucoesAgente = """
        Você é um assistente corporativo.
        Responda à pergunta do usuário utilizando ESTRITAMENTE as informações do contexto recuperado.
        Se a resposta não estiver no contexto, diga que a informação não consta nos documentos.
        """;

    public RagService(IChunkingService chunkingService, IEmbeddingService embeddingService, IVectorStore vectorStore, IChatClient chatClient, IOptions<RagOptions> ragOptions, ILogger<RagService> logger)
    {
        _chunkingService = chunkingService;
        _embeddingService = embeddingService;
        _vectorStore = vectorStore;
        _chatClient = chatClient;
        _ragOptions = ragOptions;
        _logger = logger;

        _options = _ragOptions.Value;
    }

    public async Task<int> IngerirDocumentoAsync(string documentoId, string conteudo, CancellationToken cancellationToken = default)
    {
        var pedacos = _chunkingService.FazerChunking(conteudo);
        if (pedacos.Count == 0)
            return 0;

        var vetores = await _embeddingService.GerarEmbeddingsAsync(pedacos, cancellationToken: cancellationToken); // Com os pedaços gerados [Chunks], é gerado os embeddings para cada pedaço de texto.
        if (pedacos.Count != vetores.Count)
            throw new InvalidOperationException($"Divergência: {pedacos.Count} chunks gerados, mas {vetores.Count} embeddings retornados.");

        // Percorre os pedaços [Chunks] e vetores para criar registros de vetor (VectorRecord) e insere no armazenamento vetorial (VectorStore).
        // Para cada pedaço [Chunk], cria um registro de vetor com ID único, texto do pedaço, embedding correspondente, origem (documentoId) e índice do chunk. Em seguida, insere esses registros no armazenamento vetorial.
        var records = pedacos.Select((texto, i) => new VectorRecord
        {
            Id = $"{documentoId}_chunk_{i}",
            Document = texto,
            Embedding = vetores[i], // Aqui, o vetor correspondente ao pedaço de texto é atribuído ao registro de vetor.
            Origem = documentoId,
            Chunk = i
        }).ToList();

        await _vectorStore.UpsertAsync(records, cancellationToken);
        _logger.LogInformation("Documento {DocumentoId} indexado com {Chunks} chunks.", documentoId, records.Count);

        return records.Count;
    }

    public async Task<RespostaRag> ConsultarAsync(string pergunta, int topK, CancellationToken cancellationToken = default)
    {
        var inicioTotal = Stopwatch.GetTimestamp();
        var inicioEmbed = Stopwatch.GetTimestamp();

        var vetorPergunta = (await _embeddingService.GerarEmbeddingsAsync([pergunta], pausaSegundos: 0, cancellationToken: cancellationToken))[0];
        var tempoEmbedMs = ElapsedMs(inicioEmbed);

        var inicioBusca = Stopwatch.GetTimestamp();
        var hits = await _vectorStore.QueryAsync(vetorPergunta, topK, cancellationToken);
        var tempoBuscaMs = ElapsedMs(inicioBusca);

        if (hits.Count == 0)
        {
            return new RespostaRag
            {
                Pergunta = pergunta,
                Resposta = "Nenhuma informação encontrada na base de conhecimento.",
                FontesConsultadas = [],
                Metricas = new JsonObject
                {
                    ["latencia_ms"] = new JsonObject
                    {
                        ["embedding"] = tempoEmbedMs,
                        ["busca_vetorial"] = tempoBuscaMs,
                        ["llm"] = 0.0,
                        ["total"] = ElapsedMs(inicioTotal)
                    },
                    ["tokens"] = new JsonObject
                    {
                        ["prompt"] = 0,
                        ["resposta"] = 0,
                        ["total"] = 0,
                        ["cache"] = 0
                    },
                    ["similaridade"] = new JsonObject
                    {
                        ["chunks_retornados"] = 0
                    },
                    ["custo_estimado_usd"] = 0.0
                }
            };
        }

        var trechos = hits.Select(h => h.Document).ToList();
        var distancias = hits.Select(h => h.Distance).ToList();
        var similaridadeMedia = Math.Round(distancias.Average(), 4);
        var melhorDistancia = Math.Round(distancias.Min(), 4);
        var contexto = string.Join("\n\n", trechos.Select(t => $"- {t}"));

        var searchAdapter = (string _, CancellationToken ct) =>
        {
            ct.ThrowIfCancellationRequested();

            IEnumerable<TextSearchProvider.TextSearchResult> results = hits.Select(h =>
                new TextSearchProvider.TextSearchResult
                {
                    SourceName = h.Origem,
                    Text = h.Document
                });

            return Task.FromResult(results);
        };

        AIAgent agent = _chatClient.AsAIAgent(new ChatClientAgentOptions
        {
            Name = "assistente-corporativo-rag",
            ChatOptions = new ChatOptions
            {
                Instructions = InstrucoesAgente,
                Temperature = 0.1f
            },
            AIContextProviders =
            [
                new TextSearchProvider(searchAdapter, new TextSearchProviderOptions
                {
                    SearchTime = TextSearchProviderOptions.TextSearchBehavior.BeforeAIInvoke,
                    ContextPrompt = """
                        CONTEXTO:
                        Utilize ESTRITAMENTE as informações abaixo. Se a resposta não estiver no contexto, diga que a informação não consta nos documentos.
                        """,
                    CitationsPrompt = string.Empty
                })
            ]
        });

        var inicioLlm = Stopwatch.GetTimestamp();

        AgentResponse respostaAgente = await agent.RunAsync(pergunta, cancellationToken: cancellationToken);

        var tempoLlmMs = ElapsedMs(inicioLlm);
        var tempoTotalMs = ElapsedMs(inicioTotal);

        var textoResposta = respostaAgente.Text ?? string.Empty;
        var usage = respostaAgente.Usage;

        var promptTokens = (int)(usage?.InputTokenCount ?? 0);
        var respostaTokens = (int)(usage?.OutputTokenCount ?? 0);

        var totalTokens = (int)(usage?.TotalTokenCount ?? promptTokens + respostaTokens);

        var cacheTokens = 0;
        if (usage?.AdditionalCounts is not null && usage.AdditionalCounts.TryGetValue("cached_content_token_count", out var cached))
            cacheTokens = (int)cached;

        var custoInput = (promptTokens / 1_000_000.0) * _options.PrecoInputPorMilhao;
        var custoOutput = (respostaTokens / 1_000_000.0) * _options.PrecoOutputPorMilhao;
        var custoTotalUsd = Math.Round(custoInput + custoOutput, 6);

        return new RespostaRag
        {
            Pergunta = pergunta,
            Resposta = textoResposta,
            FontesConsultadas = trechos,
            Metricas = new JsonObject
            {
                ["latencia_ms"] = new JsonObject
                {
                    ["geracao_embedding"] = tempoEmbedMs,
                    ["busca_vetorial"] = tempoBuscaMs,
                    ["inferencia_llm"] = tempoLlmMs,
                    ["tempo_total"] = tempoTotalMs
                },
                ["tokens"] = new JsonObject
                {
                    ["prompt_tokens"] = promptTokens,
                    ["resposta_tokens"] = respostaTokens,
                    ["total_tokens"] = totalTokens,
                    ["cached_tokens"] = cacheTokens
                },
                ["qualidade_retrieval"] = new JsonObject
                {
                    ["chunks_recuperados"] = trechos.Count,
                    ["melhor_distancia_cosseno"] = melhorDistancia,
                    ["distancia_media_cosseno"] = similaridadeMedia,
                    ["caracteres_contexto"] = contexto.Length
                },
                ["governanca_modelo"] = new JsonObject
                {
                    ["modelo_utilizado"] = _options.ModeloLlm,
                    ["finish_reason"] = "STOP",
                    ["caracteres_resposta"] = textoResposta.Length,
                    ["framework"] = "Microsoft Agent Framework"
                },
                ["custo_estimado_usd"] = custoTotalUsd
            }
        };
    }

    public async Task<int> ResetarBaseAsync(CancellationToken cancellationToken = default)
    {
        var removidos = await _vectorStore.ClearAsync(cancellationToken);
        _logger.LogInformation("Base vetorial resetada. Registros removidos: {Removidos}.", removidos);

        return removidos;
    }

    private static double ElapsedMs(long startTimestamp) => Math.Round(Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds, 2);
}
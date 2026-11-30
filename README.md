# MMarcos RAG — .NET · Microsoft Agent Framework · Gemini

Microsserviço de **RAG corporativo** em .NET, com interface Blazor e exposição via **MCP** (Model Context Protocol).

A aplicação indexa documentos (texto/PDF), realiza busca semântica e responde com **grounding** (anti-alucinação), telemetria de latência/tokens e custo estimado (FinOps). A orquestração da geração usa o **Microsoft Agent Framework (MAF)** sobre o **Gemini**.

> Repositório: [mauriciomarcos/dotnet-ai-rag](https://github.com/mauriciomarcos/dotnet-ai-rag)

---

## Visão geral

| Camada | Projeto | Responsabilidade |
|--------|---------|------------------|
| API | `src/ApiRag` | Ingestão, consulta RAG, reset da base, OpenAPI, servidor MCP |
| UI | `src/WebBlazor` | Console Blazor (ingest, query, reset) |
| Persistência | `src/chroma_db` | Store vetorial local (JSON) — equivalente didático a um PersistentClient |

```text
Documento (TXT/PDF)
  → chunking + overlap
  → embeddings (gemini-embedding-2)
  → store vetorial local

Pergunta
  → embedding da pergunta
  → Top-K por distância de cosseno
  → ChatClientAgent + TextSearchProvider (MAF)
  → resposta + fontes + métricas
```

---

## Stack

- **.NET 10** / ASP.NET Core Minimal APIs  
- **Blazor** (Interactive Server)  
- **Microsoft Agent Framework** (`Microsoft.Agents.AI`)  
- **Microsoft.Extensions.AI** + **Google.GenAI** (Gemini)  
- **ModelContextProtocol.AspNetCore** (MCP Streamable HTTP)  
- **PdfPig** (extração de PDF)  
- Store vetorial local persistente (JSON)

---

## Pré-requisitos

- [.NET SDK 10+](https://dotnet.microsoft.com/download)
- Chave de API do [Google AI Studio](https://aistudio.google.com/) (Gemini)

---

## Configuração

1. Clone o repositório:

```bash
git clone https://github.com/mauriciomarcos/dotnet-ai-rag.git
cd dotnet-ai-rag
```

2. Crie o arquivo `.env` em `src/ApiRag/` (use `.env.example` como base):

```env
GEMINI_API_KEY=sua_chave_aqui
```

Alternativas suportadas: `GOOGLE_GENAI_API_KEY`, `GOOGLE_API_KEY`.

Modelos opcionais:

```env
GOOGLE_GENAI_MODEL=gemini-3.5-flash
GOOGLE_EMBEDDING_MODEL=gemini-embedding-2
```

Parâmetros de RAG (chunk size, preços FinOps, path do store) ficam em `src/ApiRag/appsettings.json` na seção `Rag`.

> **Não versione** `.env` nem a pasta `chroma_db` com dados sensíveis.

---

## Execução

Abra **dois terminais**:

```bash
# Terminal 1 — API (http://127.0.0.1:8000)
cd src/ApiRag
dotnet run --launch-profile http

# Terminal 2 — Blazor (http://127.0.0.1:5100)
cd src/WebBlazor
dotnet run --launch-profile http
```

Ou abra a solution `RagDotnet.sln` no Visual Studio / Cursor e execute ambos os projetos.

---

## API REST

Base: `http://127.0.0.1:8000`

| Método | Rota | Descrição |
|--------|------|-----------|
| `GET` | `/health` | Liveness |
| `POST` | `/ingest` | Indexa texto JSON (`documento_id`, `conteudo`) |
| `POST` | `/ingest/arquivo` | Indexa upload `.pdf` / `.txt` |
| `POST` | `/query` | Consulta RAG (`pergunta`, `top_k`) |
| `POST` | `/reset` | Limpa todos os registros vetoriais |
| `GET` | `/openapi/v1.json` | OpenAPI (Development) |

### Exemplos

**Ingestão**

```bash
curl -X POST http://127.0.0.1:8000/ingest \
  -H "Content-Type: application/json" \
  -d "{\"documento_id\":\"politica_ti\",\"conteudo\":\"Troca de senha a cada 90 dias...\"}"
```

**Consulta**

```bash
curl -X POST http://127.0.0.1:8000/query \
  -H "Content-Type: application/json" \
  -d "{\"pergunta\":\"Qual a regra de troca de senha?\",\"top_k\":3}"
```

A resposta de `/query` inclui `resposta`, `fontes_consultadas` e `metricas` (latência por etapa, tokens, qualidade do retrieval e custo estimado em USD).

---

## Interface Blazor

UI no estilo console corporativo (tema escuro):

- **Home** — atalhos, administração e **Reset Banco de Dados** (com confirmação Sim/Cancelar)
- **Ingestão** — texto e upload de arquivo
- **Consulta** — pergunta, Top-K, fontes e métricas
- Status da API no header (`/health`)

A URL da API é configurável em `src/WebBlazor/appsettings.json` → `RagApi:BaseUrl`.

---

## MCP (Model Context Protocol)

Além do REST, a API expõe um servidor MCP em:

```text
http://127.0.0.1:8000/mcp
```

### Tools

| Tool | Descrição |
|------|-----------|
| `IngerirDocumento` | Indexa texto na base vetorial |
| `ConsultarBase` | Consulta RAG com grounding |

Implementação: `src/ApiRag/Mcp/RagMcpTools.cs` (reutiliza `IRagService`).

### Cursor

Com a API em execução, configure em `.cursor/mcp.json` (projeto) ou `~/.cursor/mcp.json` (global):

```json
{
  "mcpServers": {
    "mmarcos-rag": {
      "url": "http://127.0.0.1:8000/mcp"
    }
  }
}
```

Em **Settings → MCP**, confirme que o servidor está conectado. No Agent, as tools `IngerirDocumento` e `ConsultarBase` ficam disponíveis.

---

## Arquitetura (API)

```text
Program.cs
  ├── Minimal APIs (/health, /ingest, /query, /reset)
  └── MapMcp("/mcp")

RagService
  ├── ChunkingService
  ├── EmbeddingService  → IEmbeddingGenerator (Gemini)
  ├── PersistentVectorStore (JSON + cosseno)
  └── ChatClientAgent + TextSearchProvider (MAF)
```

### Conceitos-chave

- **Top-K** — quantidade de chunks recuperados para o contexto  
- **Grounding** — a LLM responde apenas com o que está nos trechos recuperados  
- **FinOps** — estimativa de custo a partir de tokens e preços configurados  
- **Singleton no store** — uma instância compartilhada da base em memória + disco  

---

## Estrutura do repositório

```text
dotnet-ai-rag/
├── RagDotnet.sln
├── nuget.config
├── README.md
└── src/
    ├── ApiRag/                 # API + MCP + RAG
    │   ├── Configuration/
    │   ├── Interfaces/Services/
    │   ├── Mcp/
    │   ├── Models/
    │   ├── Services/
    │   └── Program.cs
    ├── WebBlazor/              # UI Blazor
    └── chroma_db/              # Persistência vetorial local (gerada em runtime)
```

---

## Segurança

- Mantenha a chave Gemini apenas em `.env` / variáveis de ambiente / User Secrets  
- Em produção, restrinja CORS, proteja `/reset` e `/mcp` com autenticação  
- O store JSON local é adequado para POC/aula; para escala, considere pgvector ou serviço vetorial gerenciado  

---

## Licença

Uso educacional / demonstração. Ajuste conforme a política do seu repositório.

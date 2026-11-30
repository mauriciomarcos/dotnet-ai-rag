namespace ApiRag.Interfaces.Services;

public interface IDocumentExtractionService
{
    string ExtrairTexto(string nomeArquivo, byte[] conteudoBytes);
}
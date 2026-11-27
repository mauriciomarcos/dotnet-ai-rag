using System.Text;
using UglyToad.PdfPig;

namespace ApiRag.Services;

public interface IDocumentExtractionService
{
    string ExtrairTexto(string nomeArquivo, byte[] conteudoBytes);
}

public sealed class DocumentExtractionService : IDocumentExtractionService
{
    public string ExtrairTexto(string nomeArquivo, byte[] conteudoBytes)
    {
        var extensao = Path.GetExtension(nomeArquivo).TrimStart('.').ToLowerInvariant();

        if (extensao == "txt")        
            return Encoding.UTF8.GetString(conteudoBytes);
        
        if (extensao == "pdf")
        {
            using var stream = new MemoryStream(conteudoBytes);
            using var document = PdfDocument.Open(stream);
            var sb = new StringBuilder();
            foreach (var page in document.GetPages())
            {
                var texto = page.Text;
                if (!string.IsNullOrWhiteSpace(texto))                
                    sb.AppendLine(texto);                
            }

            return sb.ToString();
        }

        return Encoding.UTF8.GetString(conteudoBytes);
    }
}
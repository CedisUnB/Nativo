using Munduruku.ImportApi.Models;

namespace Munduruku.ImportApi.Services;

public interface ITraducaoImportService
{
    Task<ImportarTraducoesResponse> ImportarAsync(
        Stream arquivoStream,
        string nomeArquivo,
        ImportarTraducoesOptions options,
        CancellationToken cancellationToken = default);
}

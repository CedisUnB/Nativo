using Munduruku.ImportApi.Models;

namespace Munduruku.ImportApi.Services;

public interface ITraducaoFileParser
{
    ParseTraducoesResult Parse(TextReader reader, bool inverterColunas = false);
    Task<ParseTraducoesResult> ParseAsync(Stream stream, bool inverterColunas = false, CancellationToken cancellationToken = default);
}

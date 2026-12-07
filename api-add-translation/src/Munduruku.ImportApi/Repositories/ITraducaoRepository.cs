namespace Munduruku.ImportApi.Repositories;

public interface ITraducaoRepository
{
    string Ambiente { get; }
    string? ProjetoId { get; }

    Task<(string DiscursoId, bool Criado)> ObterOuCriarDiscursoAsync(
        string texto,
        string idioma,
        string categoria,
        CancellationToken cancellationToken = default);

    Task<bool> CriarTraducaoSeNaoExistirAsync(
        string discursoId,
        string discursoTexto,
        string traducaoTexto,
        string idiomaTraducao,
        string? usuarioId,
        CancellationToken cancellationToken = default);
}

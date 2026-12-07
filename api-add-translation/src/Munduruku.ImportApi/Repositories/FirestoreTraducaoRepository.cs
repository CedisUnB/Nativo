using Google.Cloud.Firestore;
using Microsoft.Extensions.Options;
using Munduruku.ImportApi.Configuration;
using Munduruku.ImportApi.Infrastructure;

namespace Munduruku.ImportApi.Repositories;

/// <summary>
/// Persiste discursos e traduções no Firebase Firestore seguindo exatamente o esquema
/// utilizado pela API Python do projeto (coleções "discurso" e "traducao").
/// </summary>
public sealed class FirestoreTraducaoRepository : ITraducaoRepository
{
    private readonly IFirestoreConnectionProvider _connectionProvider;
    private readonly FirebaseOptions _options;

    public FirestoreTraducaoRepository(
        IFirestoreConnectionProvider connectionProvider,
        IOptions<FirebaseOptions> options)
    {
        _connectionProvider = connectionProvider;
        _options = options.Value;
    }

    public string Ambiente => _connectionProvider.Ambiente;
    public string? ProjetoId => _connectionProvider.ProjetoId;

    public async Task<(string DiscursoId, bool Criado)> ObterOuCriarDiscursoAsync(
        string texto,
        string idioma,
        string categoria,
        CancellationToken cancellationToken = default)
    {
        var db = _connectionProvider.GetDatabase();
        var discursosRef = db.Collection(_options.DiscursoCollection);

        var existenteQuery = discursosRef
            .WhereEqualTo("texto", texto)
            .WhereEqualTo("idioma", idioma)
            .Limit(1);

        var snapshot = await existenteQuery.GetSnapshotAsync(cancellationToken);
        if (snapshot.Documents.Count > 0)
        {
            return (snapshot.Documents[0].Id, false);
        }

        var novoDocRef = discursosRef.Document();
        var dados = new Dictionary<string, object>
        {
            ["texto"] = texto,
            ["data_criacao"] = Timestamp.GetCurrentTimestamp(),
            ["idioma"] = idioma,
            ["discurso_categoria"] = categoria
        };

        await novoDocRef.SetAsync(dados, cancellationToken: cancellationToken);
        return (novoDocRef.Id, true);
    }

    public async Task<bool> CriarTraducaoSeNaoExistirAsync(
        string discursoId,
        string discursoTexto,
        string traducaoTexto,
        string idiomaTraducao,
        string? usuarioId,
        CancellationToken cancellationToken = default)
    {
        var db = _connectionProvider.GetDatabase();
        var traducoesRef = db.Collection(_options.TraducaoCollection);

        // Busca por discurso_id (índice simples padrão) e verifica duplicata em memória
        var snapshot = await traducoesRef
            .WhereEqualTo("discurso_id", discursoId)
            .GetSnapshotAsync(cancellationToken);

        foreach (var doc in snapshot.Documents)
        {
            var textoExistente = doc.TryGetValue<string>("texto", out var t) ? t : null;
            var idiomaExistente = doc.TryGetValue<string>("idioma", out var i) ? i : null;

            if (string.Equals(textoExistente, traducaoTexto, StringComparison.Ordinal) &&
                string.Equals(idiomaExistente, idiomaTraducao, StringComparison.Ordinal))
            {
                return false;
            }
        }

        var novaTraducaoRef = traducoesRef.Document();
        var dados = new Dictionary<string, object?>
        {
            ["texto"] = traducaoTexto,
            ["data_criacao"] = Timestamp.GetCurrentTimestamp(),
            ["idioma"] = idiomaTraducao,
            ["discurso"] = discursoTexto,
            ["usuario_id"] = string.IsNullOrWhiteSpace(usuarioId) ? null : usuarioId.Trim(),
            ["discurso_id"] = discursoId
        };

        await novaTraducaoRef.SetAsync(dados, cancellationToken: cancellationToken);
        return true;
    }
}

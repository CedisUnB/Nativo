namespace Munduruku.ImportApi.Models;

/// <summary>
/// Parâmetros opcionais para customizar a importação.
/// </summary>
public sealed class ImportarTraducoesOptions
{
    /// <summary>
    /// Idioma da primeira coluna (discurso). Padrão: "munduruku".
    /// </summary>
    public string IdiomaDiscurso { get; init; } = "munduruku";

    /// <summary>
    /// Idioma da segunda coluna (tradução). Padrão: "português".
    /// </summary>
    public string IdiomaTraducao { get; init; } = "português";

    /// <summary>
    /// Categoria padrão aplicada aos discursos criados. Padrão: "outros".
    /// </summary>
    public string Categoria { get; init; } = "outros";

    /// <summary>
    /// ID do usuário responsável pela importação (opcional).
    /// </summary>
    public string? UsuarioId { get; init; }

    /// <summary>
    /// Se verdadeiro, inverte a relação: coluna 2 vira discurso e coluna 1 vira tradução.
    /// </summary>
    public bool InverterColunas { get; init; }

    /// <summary>
    /// Se verdadeiro, apenas analisa o arquivo sem gravar no Firestore.
    /// </summary>
    public bool DryRun { get; init; }
}

/// <summary>
/// Resumo retornado pelos endpoints de importação/preview.
/// </summary>
public sealed record ImportarTraducoesResponse(
    string Arquivo,
    bool DryRun,
    string? AmbienteFirebase,
    string? ProjetoFirebase,
    string? UsuarioId,
    string IdiomaDiscurso,
    string IdiomaTraducao,
    string Categoria,
    int TotalParesValidos,
    int DiscursosCriados,
    int DiscursosReutilizados,
    int TraducoesCriadas,
    int TraducoesDuplicadasIgnoradas,
    int TotalIgnoradosSemTraducao,
    int CabecalhosIgnorados,
    IReadOnlyList<EntradaIgnorada> Ignorados,
    IReadOnlyList<string> Erros,
    IReadOnlyList<TraducaoPar>? PreviewPares = null
);

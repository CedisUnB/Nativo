namespace Munduruku.ImportApi.Models;

/// <summary>
/// Par de discurso e tradução extraído do arquivo.
/// </summary>
public sealed record TraducaoPar(
    int Linha,
    int ParNaLinha,
    string DiscursoOriginal,
    string TraducaoOriginal,
    string DiscursoNormalizado,
    string TraducaoNormalizada
);

/// <summary>
/// Entrada do arquivo ignorada durante o parsing (ex.: palavra sem tradução).
/// </summary>
public sealed record EntradaIgnorada(
    int Linha,
    int ParNaLinha,
    string? TextoColuna1,
    string? TextoColuna2,
    string Motivo
);

/// <summary>
/// Resultado completo do parsing de um arquivo de traduções.
/// </summary>
public sealed record ParseTraducoesResult(
    IReadOnlyList<TraducaoPar> ParesValidos,
    IReadOnlyList<EntradaIgnorada> Ignorados,
    int CabecalhosIgnorados
);

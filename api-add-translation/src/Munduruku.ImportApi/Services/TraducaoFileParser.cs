using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Munduruku.ImportApi.Models;

namespace Munduruku.ImportApi.Services;

/// <summary>
/// Faz o parsing de arquivos de traduções em formato de tabela Markdown (2 ou 4+ colunas)
/// ou texto delimitado (CSV/TSV com ';', ',' ou '\t').
/// </summary>
public sealed partial class TraducaoFileParser : ITraducaoFileParser
{
    private static readonly CultureInfo PtBrCulture = CultureInfo.GetCultureInfo("pt-BR");

    private static readonly HashSet<string> CsvHeaderTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "munduruku", "mõnjoroko", "monjoroko", "portugues", "português",
        "discurso", "traducao", "tradução", "origem", "destino", "palavra"
    };

    public async Task<ParseTraducoesResult> ParseAsync(
        Stream stream,
        bool inverterColunas = false,
        CancellationToken cancellationToken = default)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var content = await reader.ReadToEndAsync(cancellationToken);
        using var stringReader = new StringReader(content);
        return Parse(stringReader, inverterColunas);
    }

    public ParseTraducoesResult Parse(TextReader reader, bool inverterColunas = false)
    {
        var paresValidos = new List<TraducaoPar>();
        var ignorados = new List<EntradaIgnorada>();
        var cabecalhosIgnorados = 0;
        var numeroLinha = 0;

        string? linhaBruta;
        while ((linhaBruta = reader.ReadLine()) is not null)
        {
            numeroLinha++;
            var linha = linhaBruta.Trim();

            if (string.IsNullOrWhiteSpace(linha))
            {
                continue;
            }

            if (linha.Contains('|'))
            {
                ProcessarLinhaTabelaMarkdown(linha, numeroLinha, inverterColunas, paresValidos, ignorados, ref cabecalhosIgnorados);
            }
            else if (TentarDividirLinhaDelimitada(linha, out var col1, out var col2))
            {
                ProcessarPar(col1, col2, numeroLinha, 1, inverterColunas, ehDelimited: true, paresValidos, ignorados, ref cabecalhosIgnorados);
            }
            else
            {
                // Linhas de título isoladas (ex.: "Mõnjoroko") são tratadas como cabeçalho
                cabecalhosIgnorados++;
            }
        }

        return new ParseTraducoesResult(paresValidos, ignorados, cabecalhosIgnorados);
    }

    private static void ProcessarLinhaTabelaMarkdown(
        string linha,
        int numeroLinha,
        bool inverterColunas,
        List<TraducaoPar> paresValidos,
        List<EntradaIgnorada> ignorados,
        ref int cabecalhosIgnorados)
    {
        // Remove pipes externos opcionais: "| a | b | c | d |" -> "a | b | c | d"
        var semBordas = linha;
        if (semBordas.StartsWith('|'))
        {
            semBordas = semBordas[1..];
        }

        if (semBordas.EndsWith('|'))
        {
            semBordas = semBordas[..^1];
        }

        var celulas = semBordas.Split('|').Select(LimparTexto).ToArray();

        // Linha completamente vazia na tabela (ex.: |  |  |  |  |)
        if (celulas.Length == 0 || celulas.All(string.IsNullOrEmpty))
        {
            return;
        }

        // Linha separadora Markdown (ex.: |---|---|---|---|:---:|)
        if (celulas.Any(c => MarkdownSeparatorRegex().IsMatch(c)) &&
            celulas.All(c => string.IsNullOrEmpty(c) || MarkdownSeparatorRegex().IsMatch(c)))
        {
            cabecalhosIgnorados++;
            return;
        }

        // Agrupa em pares (col 0 & 1, col 2 & 3, ...)
        var parIndice = 0;
        for (var i = 0; i < celulas.Length; i += 2)
        {
            parIndice++;
            var col1 = celulas[i];
            var col2 = i + 1 < celulas.Length ? celulas[i + 1] : string.Empty;

            ProcessarPar(col1, col2, numeroLinha, parIndice, inverterColunas, ehDelimited: false, paresValidos, ignorados, ref cabecalhosIgnorados);
        }
    }

    private static void ProcessarPar(
        string col1,
        string col2,
        int numeroLinha,
        int parIndice,
        bool inverterColunas,
        bool ehDelimited,
        List<TraducaoPar> paresValidos,
        List<EntradaIgnorada> ignorados,
        ref int cabecalhosIgnorados)
    {
        var temCol1 = !string.IsNullOrWhiteSpace(col1);
        var temCol2 = !string.IsNullOrWhiteSpace(col2);

        if (!temCol1 && !temCol2)
        {
            return;
        }

        // Cabeçalho de letra do alfabeto (ex.: "| A | |" ou "| Ǧ | |")
        if (temCol1 && !temCol2 && EhCabecalhoDeLetra(col1))
        {
            cabecalhosIgnorados++;
            return;
        }

        // Cabeçalho de colunas em CSV/Markdown (ex.: "Munduruku;Português")
        if (temCol1 && temCol2 && (ehDelimited || numeroLinha <= 2) &&
            CsvHeaderTokens.Contains(col1) && CsvHeaderTokens.Contains(col2))
        {
            cabecalhosIgnorados++;
            return;
        }

        if (!temCol2)
        {
            ignorados.Add(new EntradaIgnorada(
                numeroLinha,
                parIndice,
                col1,
                null,
                "Tradução ausente"));
            return;
        }

        if (!temCol1)
        {
            ignorados.Add(new EntradaIgnorada(
                numeroLinha,
                parIndice,
                null,
                col2,
                "Palavra de origem ausente"));
            return;
        }

        var discursoOriginal = inverterColunas ? col2 : col1;
        var traducaoOriginal = inverterColunas ? col1 : col2;

        paresValidos.Add(new TraducaoPar(
            numeroLinha,
            parIndice,
            discursoOriginal,
            traducaoOriginal,
            discursoOriginal.ToLower(PtBrCulture),
            traducaoOriginal.ToLower(PtBrCulture)));
    }

    private static bool TentarDividirLinhaDelimitada(string linha, out string col1, out string col2)
    {
        char[] delimitadores = ['\t', ';', ','];
        foreach (var delim in delimitadores)
        {
            var partes = linha.Split(delim);
            if (partes.Length == 2)
            {
                col1 = LimparTexto(partes[0].Trim('"'));
                col2 = LimparTexto(partes[1].Trim('"'));
                return true;
            }
        }

        col1 = string.Empty;
        col2 = string.Empty;
        return false;
    }

    private static bool EhCabecalhoDeLetra(string texto)
    {
        var enumerator = StringInfo.GetTextElementEnumerator(texto);
        var count = 0;
        string? primeiroElemento = null;

        while (enumerator.MoveNext())
        {
            count++;
            primeiroElemento ??= enumerator.GetTextElement();
            if (count > 1)
            {
                return false;
            }
        }

        return count == 1 && !string.IsNullOrEmpty(primeiroElemento) && char.IsLetter(primeiroElemento[0]);
    }

    private static string LimparTexto(string valor)
    {
        var trimmed = valor.Trim();
        return string.IsNullOrEmpty(trimmed)
            ? string.Empty
            : MultiWhitespaceRegex().Replace(trimmed, " ");
    }

    [GeneratedRegex(@"^:?-+:?$")]
    private static partial Regex MarkdownSeparatorRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiWhitespaceRegex();
}

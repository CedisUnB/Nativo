using Munduruku.ImportApi.Services;

namespace Munduruku.ImportApi.Tests;

public sealed class TraducaoFileParserTests
{
    private readonly TraducaoFileParser _parser = new();

    [Fact]
    public void Parse_TabelaQuatroColunasComCabecalhosESemTraducao_ExtraiCorretamente()
    {
        const string conteudo = """
            Mõnjoroko
            | A    |  | B    |  |
            | Axĩma    | Peixe    | Bio    | Anta    |
            | Aware    |  | Bẽğ’i    |  |
            | E   |  | Ǧ    |  |
            | Ebapũğ    | Nº Três    | Ǧudup’a   | Buriti   |
            |  |  |  |  |
            """;

        using var reader = new StringReader(conteudo);
        var result = _parser.Parse(reader);

        Assert.Equal(4, result.ParesValidos.Count);
        Assert.Equal("axĩma", result.ParesValidos[0].DiscursoNormalizado);
        Assert.Equal("peixe", result.ParesValidos[0].TraducaoNormalizada);
        Assert.Equal("bio", result.ParesValidos[1].DiscursoNormalizado);
        Assert.Equal("anta", result.ParesValidos[1].TraducaoNormalizada);
        Assert.Equal("ebapũğ", result.ParesValidos[2].DiscursoNormalizado);
        Assert.Equal("nº três", result.ParesValidos[2].TraducaoNormalizada);
        Assert.Equal("ǧudup’a", result.ParesValidos[3].DiscursoNormalizado);
        Assert.Equal("buriti", result.ParesValidos[3].TraducaoNormalizada);

        // Cabeçalhos: "Mõnjoroko", "A", "B", "E", "Ǧ"
        Assert.Equal(5, result.CabecalhosIgnorados);

        // Sem tradução: "Aware", "Bẽğ’i"
        Assert.Equal(2, result.Ignorados.Count);
        Assert.Contains(result.Ignorados, i => i.TextoColuna1 == "Aware" && i.Motivo == "Tradução ausente");
        Assert.Contains(result.Ignorados, i => i.TextoColuna1 == "Bẽğ’i" && i.Motivo == "Tradução ausente");
    }

    [Fact]
    public void Parse_InverterColunas_Coluna2ViraDiscursoEColuna1ViraTraducao()
    {
        const string conteudo = "| Axĩma | Peixe |";

        using var reader = new StringReader(conteudo);
        var result = _parser.Parse(reader, inverterColunas: true);

        var par = Assert.Single(result.ParesValidos);
        Assert.Equal("Peixe", par.DiscursoOriginal);
        Assert.Equal("Axĩma", par.TraducaoOriginal);
        Assert.Equal("peixe", par.DiscursoNormalizado);
        Assert.Equal("axĩma", par.TraducaoNormalizada);
    }

    [Fact]
    public void Parse_ArquivoCsvComCabecalho_IgnoraCabecalhoEExtraiPares()
    {
        const string conteudo = """
            Munduruku;Português
            Axĩma;Peixe
            Apat;Jacaré
            Aware;
            """;

        using var reader = new StringReader(conteudo);
        var result = _parser.Parse(reader);

        Assert.Equal(2, result.ParesValidos.Count);
        Assert.Equal(1, result.CabecalhosIgnorados);
        Assert.Single(result.Ignorados);
    }

    [Fact]
    public async Task ParseAsync_ArquivoExemploMunduruku_ExtraiTodosOsParesValidosEListaSemTraducao()
    {
        var caminhoArquivo = LocalizarArquivoExemplo();
        await using var stream = File.OpenRead(caminhoArquivo);

        var result = await _parser.ParseAsync(stream);

        // Verifica algumas palavras chave do início, meio e fim
        Assert.Contains(result.ParesValidos, p => p.DiscursoNormalizado == "axĩma" && p.TraducaoNormalizada == "peixe");
        Assert.Contains(result.ParesValidos, p => p.DiscursoNormalizado == "ǧudup’a" && p.TraducaoNormalizada == "buriti");
        Assert.Contains(result.ParesValidos, p => p.DiscursoNormalizado == "yoba’a" && p.TraducaoNormalizada == "balaio");
        Assert.Contains(result.ParesValidos, p => p.DiscursoNormalizado == "yoba’a" && p.TraducaoNormalizada == "abil");

        // Nenhum cabeçalho de letra única (A..Y, Ǧ) deve aparecer como palavra ignorada sem tradução
        Assert.DoesNotContain(result.Ignorados, i => i.TextoColuna1 is { Length: 1 });

        // Palavras sem tradução devem ser registradas em Ignorados
        Assert.Contains(result.Ignorados, i => i.TextoColuna1 == "Aware");
        Assert.Contains(result.Ignorados, i => i.TextoColuna1 == "Erek");
        Assert.Contains(result.Ignorados, i => i.TextoColuna1 == "Yopti");

        // Total esperado do arquivo Mõnjoroko fornecido
        Assert.True(result.ParesValidos.Count > 150, $"Esperava mais de 150 pares válidos, obteve {result.ParesValidos.Count}.");
        Assert.Equal(21, result.Ignorados.Count);
    }

    private static string LocalizarArquivoExemplo()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidato = Path.Combine(dir.FullName, "data", "traducoes_munduruku.md");
            if (File.Exists(candidato))
            {
                return candidato;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException("Arquivo de exemplo data/traducoes_munduruku.md não encontrado.");
    }
}

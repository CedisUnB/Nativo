using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Munduruku.ImportApi.Configuration;
using Munduruku.ImportApi.Models;
using Munduruku.ImportApi.Repositories;
using Munduruku.ImportApi.Services;

namespace Munduruku.ImportApi.Tests;

public sealed class TraducaoImportServiceTests
{
    private sealed class FakeTraducaoRepository : ITraducaoRepository
    {
        private readonly Dictionary<(string Texto, string Idioma), string> _discursos = new();
        private readonly HashSet<(string DiscursoId, string Texto, string Idioma)> _traducoes = new();
        private int _seq = 1;

        public string Ambiente => "HML";
        public string? ProjetoId => "nativo-hml-test";

        public int DiscursosSalvosCount => _discursos.Count;
        public int TraducoesSalvasCount => _traducoes.Count;

        public Task<(string DiscursoId, bool Criado)> ObterOuCriarDiscursoAsync(
            string texto,
            string idioma,
            string categoria,
            CancellationToken cancellationToken = default)
        {
            var chave = (texto, idioma);
            if (_discursos.TryGetValue(chave, out var existente))
            {
                return Task.FromResult((existente, false));
            }

            var id = $"disc-{_seq++}";
            _discursos[chave] = id;
            return Task.FromResult((id, true));
        }

        public Task<bool> CriarTraducaoSeNaoExistirAsync(
            string discursoId,
            string discursoTexto,
            string traducaoTexto,
            string idiomaTraducao,
            string? usuarioId,
            CancellationToken cancellationToken = default)
        {
            var chave = (discursoId, traducaoTexto, idiomaTraducao);
            return Task.FromResult(_traducoes.Add(chave));
        }
    }

    [Fact]
    public async Task ImportarAsync_MesmoDiscursoComDuasTraducoes_ReutilizaDiscursoECriaDuasTraducoes()
    {
        const string conteudo = """
            | Yoba’a | Balaio |
            | Yoba’a | Abil   |
            | Yopti  |        |
            """;

        var repo = new FakeTraducaoRepository();
        var service = new TraducaoImportService(
            new TraducaoFileParser(),
            repo,
            NullLogger<TraducaoImportService>.Instance);

        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(conteudo));
        var resultado = await service.ImportarAsync(stream, "teste.md", new ImportarTraducoesOptions());

        Assert.Equal(2, resultado.TotalParesValidos);
        Assert.Equal(1, resultado.DiscursosCriados);
        Assert.Equal(1, resultado.DiscursosReutilizados);
        Assert.Equal(2, resultado.TraducoesCriadas);
        Assert.Equal(0, resultado.TraducoesDuplicadasIgnoradas);
        Assert.Equal(1, resultado.TotalIgnoradosSemTraducao);
        Assert.Empty(resultado.Erros);

        // Segunda execução com o mesmo arquivo deve ser idempotente (0 novas criações)
        await using var stream2 = new MemoryStream(Encoding.UTF8.GetBytes(conteudo));
        var resultado2 = await service.ImportarAsync(stream2, "teste.md", new ImportarTraducoesOptions());

        Assert.Equal(0, resultado2.DiscursosCriados);
        Assert.Equal(2, resultado2.DiscursosReutilizados);
        Assert.Equal(0, resultado2.TraducoesCriadas);
        Assert.Equal(2, resultado2.TraducoesDuplicadasIgnoradas);
        Assert.Equal(1, repo.DiscursosSalvosCount);
        Assert.Equal(2, repo.TraducoesSalvasCount);
    }

    [Fact]
    public async Task ImportarAsync_DryRun_NaoPersisteNoRepositorioERetornaPreview()
    {
        const string conteudo = "| Axĩma | Peixe |";
        var repo = new FakeTraducaoRepository();
        var service = new TraducaoImportService(
            new TraducaoFileParser(),
            repo,
            NullLogger<TraducaoImportService>.Instance);

        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(conteudo));
        var resultado = await service.ImportarAsync(stream, "teste.md", new ImportarTraducoesOptions { DryRun = true });

        Assert.True(resultado.DryRun);
        Assert.Equal(1, resultado.TotalParesValidos);
        Assert.Equal(0, resultado.DiscursosCriados);
        Assert.Equal(0, resultado.TraducoesCriadas);
        Assert.Equal(0, repo.DiscursosSalvosCount);
        Assert.NotNull(resultado.PreviewPares);
        Assert.Single(resultado.PreviewPares);
    }

    [Fact]
    public async Task ImportarAsync_IdiomasIguais_LancaArgumentException()
    {
        var service = new TraducaoImportService(
            new TraducaoFileParser(),
            new FakeTraducaoRepository(),
            NullLogger<TraducaoImportService>.Instance);

        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes("| Axĩma | Peixe |"));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ImportarAsync(stream, "teste.md", new ImportarTraducoesOptions
            {
                IdiomaDiscurso = "munduruku",
                IdiomaTraducao = "munduruku"
            }));
    }

    [Fact]
    public void DotEnvReader_LeJsonMultilinhaComAspasSimples()
    {
        const string env = """
            FLASK_DEBUG=1
            FIREBASE_KEY_JSON_HML='{
              "type": "service_account",
              "project_id": "nativo-hml"
            }'
            """;

        var vars = DotEnvReader.Parse(env);

        Assert.Equal("1", vars["FLASK_DEBUG"]);
        Assert.Contains("\"project_id\": \"nativo-hml\"", vars["FIREBASE_KEY_JSON_HML"]);
    }
}

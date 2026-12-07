using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Munduruku.ImportApi.Models;
using Munduruku.ImportApi.Repositories;

namespace Munduruku.ImportApi.Tests;

public sealed class TraducoesAuthTests
{
    private const string TestJwtSecret = "chave-secreta-de-teste-super-segura-com-mais-de-32-bytes-123456";

    private sealed class RecordingTraducaoRepository : ITraducaoRepository
    {
        public string Ambiente => "HML";
        public string? ProjetoId => "nativo-hml-test";
        public List<(string DiscursoTexto, string TraducaoTexto, string? UsuarioId)> TraducoesGravadas { get; } = [];

        public Task<(string DiscursoId, bool Criado)> ObterOuCriarDiscursoAsync(
            string texto,
            string idioma,
            string categoria,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(($"disc-{texto}", true));
        }

        public Task<bool> CriarTraducaoSeNaoExistirAsync(
            string discursoId,
            string discursoTexto,
            string traducaoTexto,
            string idiomaTraducao,
            string? usuarioId,
            CancellationToken cancellationToken = default)
        {
            TraducoesGravadas.Add((discursoTexto, traducaoTexto, usuarioId));
            return Task.FromResult(true);
        }
    }

    private sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        public RecordingTraducaoRepository Repository { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Secret"] = TestJwtSecret,
                    ["Firebase:Environment"] = "HML"
                });
            });

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<ITraducaoRepository>();
                services.AddSingleton<ITraducaoRepository>(Repository);
            });
        }
    }

    [Fact]
    public async Task Importar_SemToken_Retorna401Unauthorized()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        using var content = CriarFormComArquivo("| Axĩma | Peixe |");

        var response = await client.PostAsync("/api/traducoes/importar", content);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(factory.Repository.TraducoesGravadas);
    }

    [Fact]
    public async Task Importar_TokenComAssinaturaInvalida_Retorna401Unauthorized()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var tokenInvalido = GerarToken("user-123", "outra-chave-completamente-diferente-32-bytes", DateTime.UtcNow.AddHours(1));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenInvalido);

        using var content = CriarFormComArquivo("| Axĩma | Peixe |");
        var response = await client.PostAsync("/api/traducoes/importar", content);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(factory.Repository.TraducoesGravadas);
    }

    [Fact]
    public async Task Importar_TokenExpirado_Retorna401Unauthorized()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var tokenExpirado = GerarToken("user-123", TestJwtSecret, DateTime.UtcNow.AddMinutes(-10));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenExpirado);

        using var content = CriarFormComArquivo("| Axĩma | Peixe |");
        var response = await client.PostAsync("/api/traducoes/importar", content);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(factory.Repository.TraducoesGravadas);
    }

    [Fact]
    public async Task Importar_TokenValidoSemClaimUsuarioId_Retorna401Unauthorized()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var tokenSemClaim = GerarToken(null, TestJwtSecret, DateTime.UtcNow.AddHours(1));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenSemClaim);

        using var content = CriarFormComArquivo("| Axĩma | Peixe |");
        var response = await client.PostAsync("/api/traducoes/importar", content);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(factory.Repository.TraducoesGravadas);
    }

    [Fact]
    public async Task Importar_TokenValidoComUsuarioId_RegistraUsuarioIdDoTokenNasTraducoes()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var token = GerarToken("prof-abc-987", TestJwtSecret, DateTime.UtcNow.AddHours(12));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var content = CriarFormComArquivo("| Axĩma | Peixe |\n| Bio | Anta |");
        var response = await client.PostAsync("/api/traducoes/importar", content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ImportarTraducoesResponse>();
        Assert.NotNull(body);
        Assert.Equal("prof-abc-987", body.UsuarioId);
        Assert.Equal(2, body.TraducoesCriadas);

        Assert.Equal(2, factory.Repository.TraducoesGravadas.Count);
        Assert.All(factory.Repository.TraducoesGravadas, item => Assert.Equal("prof-abc-987", item.UsuarioId));
    }

    [Fact]
    public async Task SwaggerJson_IncluiEsquemaBearerEPaths()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/swagger/v1/swagger.json");
        var json = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"Bearer\"", json);
        Assert.Contains("/api/traducoes/importar", json);
    }

    private static MultipartFormDataContent CriarFormComArquivo(string conteudo)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes(conteudo));
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/markdown");
        form.Add(fileContent, "arquivo", "teste.md");
        return form;
    }

    private static string GerarToken(string? usuarioId, string secret, DateTime expiresUtc)
    {
        var claims = new List<Claim>();
        if (usuarioId is not null)
        {
            claims.Add(new Claim("usuario_id", usuarioId));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            claims: claims,
            notBefore: expiresUtc.AddHours(-12),
            expires: expiresUtc,
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

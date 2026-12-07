using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Munduruku.ImportApi.Configuration;
using Munduruku.ImportApi.Models;
using Munduruku.ImportApi.Services;

namespace Munduruku.ImportApi.Controllers;

/// <summary>
/// Formulário enviado via multipart/form-data para importação de traduções.
/// </summary>
public sealed class ImportarTraducoesFormRequest
{
    /// <summary>
    /// Arquivo (.md, .txt ou .csv) contendo a tabela de traduções.
    /// </summary>
    [Required(ErrorMessage = "O arquivo é obrigatório.")]
    public IFormFile Arquivo { get; set; } = default!;

    /// <summary>
    /// Idioma da 1ª coluna (discurso). Padrão: "munduruku".
    /// </summary>
    public string IdiomaDiscurso { get; set; } = "munduruku";

    /// <summary>
    /// Idioma da 2ª coluna (tradução). Padrão: "português".
    /// </summary>
    public string IdiomaTraducao { get; set; } = "português";

    /// <summary>
    /// Categoria padrão atribuída aos discursos criados. Padrão: "outros".
    /// </summary>
    public string Categoria { get; set; } = "outros";

    /// <summary>
    /// Se verdadeiro, inverte as colunas (coluna 2 vira discurso e coluna 1 vira tradução).
    /// </summary>
    public bool InverterColunas { get; set; } = false;

    /// <summary>
    /// Se verdadeiro, apenas analisa e simula a importação sem gravar no Firestore.
    /// </summary>
    public bool DryRun { get; set; } = false;
}

[ApiController]
[Route("api/traducoes")]
[Produces("application/json")]
public sealed class TraducoesController : ControllerBase
{
    private const long TamanhoMaximoBytes = 10 * 1024 * 1024; // 10 MB

    private static readonly HashSet<string> ExtensoesPermitidas = new(StringComparer.OrdinalIgnoreCase)
    {
        ".md", ".txt", ".csv", ".tsv"
    };

    private readonly ITraducaoImportService _importService;
    private readonly JwtOptions _jwtOptions;

    public TraducoesController(
        ITraducaoImportService importService,
        IOptions<JwtOptions> jwtOptions)
    {
        _importService = importService;
        _jwtOptions = jwtOptions.Value;
    }

    /// <summary>
    /// Lê um arquivo de traduções e grava os pares válidos nas coleções "discurso" e "traducao" do Firebase Firestore,
    /// registrando o usuario_id extraído do token JWT (Authorization: Bearer &lt;token&gt;).
    /// </summary>
    [HttpPost("importar")]
    [Authorize]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(TamanhoMaximoBytes)]
    [ProducesResponseType(typeof(ImportarTraducoesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ImportarTraducoesResponse>> Importar(
        [FromForm] ImportarTraducoesFormRequest request,
        CancellationToken cancellationToken)
    {
        var usuarioId = ExtrairUsuarioIdDoToken();
        if (string.IsNullOrWhiteSpace(usuarioId))
        {
            return Unauthorized(new
            {
                erro = $"Token inválido: sem ID de usuário (claim '{_jwtOptions.UsuarioIdClaim}')."
            });
        }

        var erroValidacao = ValidarArquivo(request.Arquivo);
        if (erroValidacao is not null)
        {
            return BadRequest(new { erro = erroValidacao });
        }

        try
        {
            var options = new ImportarTraducoesOptions
            {
                IdiomaDiscurso = request.IdiomaDiscurso,
                IdiomaTraducao = request.IdiomaTraducao,
                Categoria = request.Categoria,
                UsuarioId = usuarioId,
                InverterColunas = request.InverterColunas,
                DryRun = request.DryRun
            };

            await using var stream = request.Arquivo.OpenReadStream();
            var resultado = await _importService.ImportarAsync(stream, request.Arquivo.FileName, options, cancellationToken);
            return Ok(resultado);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { erro = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new { erro = ex.Message });
        }
    }

    /// <summary>
    /// Faz apenas a leitura e validação do arquivo (dry-run) sem gravar nada no banco de dados.
    /// Se um token JWT válido for enviado no cabeçalho Authorization, retorna também o usuario_id extraído.
    /// </summary>
    [HttpPost("preview")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(TamanhoMaximoBytes)]
    [ProducesResponseType(typeof(ImportarTraducoesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ImportarTraducoesResponse>> Preview(
        [FromForm] ImportarTraducoesFormRequest request,
        CancellationToken cancellationToken)
    {
        var erroValidacao = ValidarArquivo(request.Arquivo);
        if (erroValidacao is not null)
        {
            return BadRequest(new { erro = erroValidacao });
        }

        try
        {
            var options = new ImportarTraducoesOptions
            {
                IdiomaDiscurso = request.IdiomaDiscurso,
                IdiomaTraducao = request.IdiomaTraducao,
                Categoria = request.Categoria,
                UsuarioId = ExtrairUsuarioIdDoToken(),
                InverterColunas = request.InverterColunas,
                DryRun = true
            };

            await using var stream = request.Arquivo.OpenReadStream();
            var resultado = await _importService.ImportarAsync(stream, request.Arquivo.FileName, options, cancellationToken);
            return Ok(resultado);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { erro = ex.Message });
        }
    }

    private string? ExtrairUsuarioIdDoToken()
    {
        var claimName = string.IsNullOrWhiteSpace(_jwtOptions.UsuarioIdClaim)
            ? "usuario_id"
            : _jwtOptions.UsuarioIdClaim.Trim();

        var value = User.FindFirst(claimName)?.Value;
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? ValidarArquivo(IFormFile? arquivo)
    {
        if (arquivo is null || arquivo.Length == 0)
        {
            return "Envie um arquivo não vazio no campo 'arquivo'.";
        }

        if (arquivo.Length > TamanhoMaximoBytes)
        {
            return "O arquivo excede o tamanho máximo permitido de 10 MB.";
        }

        var extensao = Path.GetExtension(arquivo.FileName);
        if (!string.IsNullOrEmpty(extensao) && !ExtensoesPermitidas.Contains(extensao))
        {
            return $"Extensão '{extensao}' não suportada. Use .md, .txt, .csv ou .tsv.";
        }

        return null;
    }
}

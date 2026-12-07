using System.Globalization;
using Munduruku.ImportApi.Models;
using Munduruku.ImportApi.Repositories;

namespace Munduruku.ImportApi.Services;

public sealed class TraducaoImportService : ITraducaoImportService
{
    private static readonly CultureInfo PtBrCulture = CultureInfo.GetCultureInfo("pt-BR");

    private readonly ITraducaoFileParser _parser;
    private readonly ITraducaoRepository _repository;
    private readonly ILogger<TraducaoImportService> _logger;

    public TraducaoImportService(
        ITraducaoFileParser parser,
        ITraducaoRepository repository,
        ILogger<TraducaoImportService> logger)
    {
        _parser = parser;
        _repository = repository;
        _logger = logger;
    }

    public async Task<ImportarTraducoesResponse> ImportarAsync(
        Stream arquivoStream,
        string nomeArquivo,
        ImportarTraducoesOptions options,
        CancellationToken cancellationToken = default)
    {
        var idiomaDiscurso = (options.InverterColunas ? options.IdiomaTraducao : options.IdiomaDiscurso)
            .Trim()
            .ToLower(PtBrCulture);
        var idiomaTraducao = (options.InverterColunas ? options.IdiomaDiscurso : options.IdiomaTraducao)
            .Trim()
            .ToLower(PtBrCulture);
        var categoria = options.Categoria.Trim().ToLower(PtBrCulture);

        if (string.IsNullOrWhiteSpace(idiomaDiscurso) || string.IsNullOrWhiteSpace(idiomaTraducao))
        {
            throw new ArgumentException("Os idiomas de discurso e tradução são obrigatórios.");
        }

        if (string.Equals(idiomaDiscurso, idiomaTraducao, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Os idiomas do discurso e da tradução devem ser diferentes.");
        }

        if (string.IsNullOrWhiteSpace(categoria))
        {
            categoria = "outros";
        }

        var parseResult = await _parser.ParseAsync(arquivoStream, options.InverterColunas, cancellationToken);

        if (options.DryRun)
        {
            return new ImportarTraducoesResponse(
                Arquivo: nomeArquivo,
                DryRun: true,
                AmbienteFirebase: _repository.Ambiente,
                ProjetoFirebase: _repository.ProjetoId,
                UsuarioId: options.UsuarioId,
                IdiomaDiscurso: idiomaDiscurso,
                IdiomaTraducao: idiomaTraducao,
                Categoria: categoria,
                TotalParesValidos: parseResult.ParesValidos.Count,
                DiscursosCriados: 0,
                DiscursosReutilizados: 0,
                TraducoesCriadas: 0,
                TraducoesDuplicadasIgnoradas: 0,
                TotalIgnoradosSemTraducao: parseResult.Ignorados.Count,
                CabecalhosIgnorados: parseResult.CabecalhosIgnorados,
                Ignorados: parseResult.Ignorados,
                Erros: [],
                PreviewPares: parseResult.ParesValidos);
        }

        var discursosCriados = 0;
        var discursosReutilizados = 0;
        var traducoesCriadas = 0;
        var traducoesDuplicadas = 0;
        var erros = new List<string>();

        // Cache em memória dentro do lote para evitar buscas repetidas do mesmo discurso no mesmo arquivo
        var cacheDiscursos = new Dictionary<string, string>(StringComparer.Ordinal);
        var paresProcessadosNoLote = new HashSet<(string Discurso, string Traducao)>();

        foreach (var par in parseResult.ParesValidos)
        {
            if (!paresProcessadosNoLote.Add((par.DiscursoNormalizado, par.TraducaoNormalizada)))
            {
                traducoesDuplicadas++;
                continue;
            }

            try
            {
                if (!cacheDiscursos.TryGetValue(par.DiscursoNormalizado, out var discursoId))
                {
                    var (id, criado) = await _repository.ObterOuCriarDiscursoAsync(
                        par.DiscursoNormalizado,
                        idiomaDiscurso,
                        categoria,
                        cancellationToken);

                    discursoId = id;
                    cacheDiscursos[par.DiscursoNormalizado] = discursoId;

                    if (criado)
                    {
                        discursosCriados++;
                    }
                    else
                    {
                        discursosReutilizados++;
                    }
                }
                else
                {
                    discursosReutilizados++;
                }

                var traducaoCriada = await _repository.CriarTraducaoSeNaoExistirAsync(
                    discursoId,
                    par.DiscursoNormalizado,
                    par.TraducaoNormalizada,
                    idiomaTraducao,
                    options.UsuarioId,
                    cancellationToken);

                if (traducaoCriada)
                {
                    traducoesCriadas++;
                }
                else
                {
                    traducoesDuplicadas++;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (Exception ex)
            {
                var mensagem = $"Linha {par.Linha} (par {par.ParNaLinha}: '{par.DiscursoOriginal}' -> '{par.TraducaoOriginal}'): {ex.Message}";
                erros.Add(mensagem);
                _logger.LogError(ex, "Erro ao importar par na linha {Linha}", par.Linha);
            }
        }

        _logger.LogInformation(
            "Importação finalizada ({Arquivo}): {Criados} discursos criados, {Reutilizados} reutilizados, {Traducoes} traduções criadas, {Duplicadas} duplicadas, {Ignorados} sem tradução, {Erros} erros.",
            nomeArquivo,
            discursosCriados,
            discursosReutilizados,
            traducoesCriadas,
            traducoesDuplicadas,
            parseResult.Ignorados.Count,
            erros.Count);

        return new ImportarTraducoesResponse(
            Arquivo: nomeArquivo,
            DryRun: false,
            AmbienteFirebase: _repository.Ambiente,
            ProjetoFirebase: _repository.ProjetoId,
            UsuarioId: options.UsuarioId,
            IdiomaDiscurso: idiomaDiscurso,
            IdiomaTraducao: idiomaTraducao,
            Categoria: categoria,
            TotalParesValidos: parseResult.ParesValidos.Count,
            DiscursosCriados: discursosCriados,
            DiscursosReutilizados: discursosReutilizados,
            TraducoesCriadas: traducoesCriadas,
            TraducoesDuplicadasIgnoradas: traducoesDuplicadas,
            TotalIgnoradosSemTraducao: parseResult.Ignorados.Count,
            CabecalhosIgnorados: parseResult.CabecalhosIgnorados,
            Ignorados: parseResult.Ignorados,
            Erros: erros);
    }
}

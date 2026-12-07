using System.Text.Json;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Firestore;
using Microsoft.Extensions.Options;
using Munduruku.ImportApi.Configuration;

namespace Munduruku.ImportApi.Infrastructure;

/// <summary>
/// Resolve credenciais do Firebase (HML ou PRD) e cria a instância do FirestoreDb sob demanda.
/// Ordem de busca das credenciais:
/// 1. Configuração Firebase:CredentialsJson
/// 2. Variável de ambiente FIREBASE_KEY_JSON_HML (quando HML) ou FIREBASE_KEY_JSON (quando PRD)
/// 3. Configuração Firebase:CredentialsPath ou variável GOOGLE_APPLICATION_CREDENTIALS
/// 4. Arquivo .env indicado em Firebase:EnvFilePath (ou api/.env no repositório)
/// </summary>
public sealed class FirestoreConnectionProvider : IFirestoreConnectionProvider
{
    private readonly FirebaseOptions _options;
    private readonly ILogger<FirestoreConnectionProvider> _logger;
    private readonly Lock _lock = new();
    private FirestoreDb? _database;
    private string? _resolvedProjectId;

    public FirestoreConnectionProvider(
        IOptions<FirebaseOptions> options,
        ILogger<FirestoreConnectionProvider> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public string Ambiente => string.IsNullOrWhiteSpace(_options.Environment)
        ? "HML"
        : _options.Environment.Trim().ToUpperInvariant();

    public string? ProjetoId => _resolvedProjectId ?? _options.ProjectId;

    public FirestoreDb GetDatabase()
    {
        if (_database is not null)
        {
            return _database;
        }

        lock (_lock)
        {
            if (_database is not null)
            {
                return _database;
            }

            var jsonCredentials = ResolverCredenciaisJson();
            var projectId = ResolverProjectId(jsonCredentials);
            _resolvedProjectId = projectId;

            var googleCredential = CredentialFactory.FromJson<ServiceAccountCredential>(jsonCredentials)
                .ToGoogleCredential();

            _database = new FirestoreDbBuilder
            {
                ProjectId = projectId,
                Credential = googleCredential
            }.Build();

            _logger.LogInformation(
                "Conectado ao Firebase Firestore. Ambiente: {Ambiente}, Projeto: {ProjetoId}",
                Ambiente,
                projectId);

            return _database;
        }
    }

    private string ResolverCredenciaisJson()
    {
        var envKey = Ambiente == "HML" ? "FIREBASE_KEY_JSON_HML" : "FIREBASE_KEY_JSON";

        // 1. Configuração direta
        if (!string.IsNullOrWhiteSpace(_options.CredentialsJson))
        {
            return NormalizarJson(_options.CredentialsJson);
        }

        // 2. Variável de ambiente
        var fromEnvVar = Environment.GetEnvironmentVariable(envKey);
        if (!string.IsNullOrWhiteSpace(fromEnvVar))
        {
            return NormalizarJson(fromEnvVar);
        }

        // 3. Caminho de arquivo JSON (configuração ou GOOGLE_APPLICATION_CREDENTIALS)
        var credentialsPath = !string.IsNullOrWhiteSpace(_options.CredentialsPath)
            ? _options.CredentialsPath
            : Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");

        if (!string.IsNullOrWhiteSpace(credentialsPath))
        {
            var resolvedPath = EnvFileLocator.ResolverCaminhoArquivo(credentialsPath);
            if (resolvedPath is not null)
            {
                return NormalizarJson(File.ReadAllText(resolvedPath));
            }
        }

        // 4. Fallback para arquivo .env (ex.: ../api/.env no repositório Munduruku)
        var envFilePath = EnvFileLocator.ResolverCaminhoEnvFile(_options.EnvFilePath);
        if (envFilePath is not null)
        {
            var envVars = DotEnvReader.ReadFile(envFilePath);
            if (envVars.TryGetValue(envKey, out var jsonFromEnvFile) && !string.IsNullOrWhiteSpace(jsonFromEnvFile))
            {
                _logger.LogInformation("Credencial '{EnvKey}' carregada a partir de {EnvFilePath}.", envKey, envFilePath);
                return NormalizarJson(jsonFromEnvFile);
            }
        }

        throw new InvalidOperationException(
            $"Credenciais do Firebase não encontradas para o ambiente '{Ambiente}'. " +
            $"Configure '{envKey}', 'Firebase:CredentialsJson', 'Firebase:CredentialsPath', " +
            $"'GOOGLE_APPLICATION_CREDENTIALS' ou 'Firebase:EnvFilePath'.");
    }

    private string ResolverProjectId(string jsonCredentials)
    {
        if (!string.IsNullOrWhiteSpace(_options.ProjectId))
        {
            return _options.ProjectId.Trim();
        }

        using var doc = JsonDocument.Parse(jsonCredentials);
        if (doc.RootElement.TryGetProperty("project_id", out var projectIdProp))
        {
            var projectId = projectIdProp.GetString();
            if (!string.IsNullOrWhiteSpace(projectId))
            {
                return projectId;
            }
        }

        throw new InvalidOperationException(
            "Não foi possível determinar o 'project_id' do Firebase a partir das credenciais ou configuração.");
    }

    private static string NormalizarJson(string rawJson)
    {
        var trimmed = rawJson.Trim();
        if ((trimmed.StartsWith('\'') && trimmed.EndsWith('\'')) ||
            (trimmed.StartsWith('"') && trimmed.EndsWith('"') && !trimmed.StartsWith("{\"")))
        {
            trimmed = trimmed[1..^1].Trim();
        }

        return trimmed;
    }
}

namespace Munduruku.ImportApi.Configuration;

/// <summary>
/// Resolve o segredo JWT compatível com a API Python (JWT_SECRET).
/// Ordem de busca:
/// 1. Configuração Jwt:Secret (ou env Jwt__Secret)
/// 2. Variável de ambiente JWT_SECRET
/// 3. Arquivo .env (Jwt:EnvFilePath, Firebase:EnvFilePath ou api/.env no repositório)
/// </summary>
public static class JwtSecretResolver
{
    public static string Resolve(IConfiguration configuration)
    {
        var configuredSecret = configuration["Jwt:Secret"];
        if (!string.IsNullOrWhiteSpace(configuredSecret))
        {
            return configuredSecret.Trim();
        }

        var fromEnvVar = Environment.GetEnvironmentVariable("JWT_SECRET");
        if (!string.IsNullOrWhiteSpace(fromEnvVar))
        {
            return fromEnvVar.Trim();
        }

        var envFilePath = EnvFileLocator.ResolverCaminhoEnvFile(
            configuration["Jwt:EnvFilePath"],
            configuration["Firebase:EnvFilePath"]);

        if (envFilePath is not null)
        {
            var envVars = DotEnvReader.ReadFile(envFilePath);
            if (envVars.TryGetValue("JWT_SECRET", out var fromEnvFile) && !string.IsNullOrWhiteSpace(fromEnvFile))
            {
                return fromEnvFile.Trim();
            }
        }

        throw new InvalidOperationException(
            "Segredo JWT não encontrado. Configure 'Jwt:Secret', a variável de ambiente 'JWT_SECRET' " +
            "ou forneça um arquivo .env contendo 'JWT_SECRET'.");
    }
}

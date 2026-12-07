namespace Munduruku.ImportApi.Configuration;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>
    /// Chave secreta usada para assinar/validar tokens JWT (mesma JWT_SECRET da API Python).
    /// </summary>
    public string? Secret { get; set; }

    /// <summary>
    /// Caminho opcional para um arquivo .env contendo JWT_SECRET.
    /// </summary>
    public string? EnvFilePath { get; set; }

    /// <summary>
    /// Nome da claim que armazena o ID do usuário no token JWT. Padrão: "usuario_id".
    /// </summary>
    public string UsuarioIdClaim { get; set; } = "usuario_id";
}

namespace Munduruku.ImportApi.Configuration;

public sealed class FirebaseOptions
{
    public const string SectionName = "Firebase";

    /// <summary>
    /// Ambiente do Firebase: "HML" (padrão) ou "PRD".
    /// </summary>
    public string Environment { get; set; } = "HML";

    /// <summary>
    /// ProjectId opcional. Quando vazio, é lido automaticamente do campo "project_id" da credencial JSON.
    /// </summary>
    public string? ProjectId { get; set; }

    /// <summary>
    /// Conteúdo JSON da conta de serviço do Firebase (opcional).
    /// </summary>
    public string? CredentialsJson { get; set; }

    /// <summary>
    /// Caminho para o arquivo JSON da conta de serviço do Firebase (opcional).
    /// </summary>
    public string? CredentialsPath { get; set; }

    /// <summary>
    /// Caminho opcional para um arquivo .env contendo FIREBASE_KEY_JSON / FIREBASE_KEY_JSON_HML.
    /// </summary>
    public string? EnvFilePath { get; set; }

    /// <summary>
    /// Nome da coleção de discursos no Firestore. Padrão: "discurso".
    /// </summary>
    public string DiscursoCollection { get; set; } = "discurso";

    /// <summary>
    /// Nome da coleção de traduções no Firestore. Padrão: "traducao".
    /// </summary>
    public string TraducaoCollection { get; set; } = "traducao";
}

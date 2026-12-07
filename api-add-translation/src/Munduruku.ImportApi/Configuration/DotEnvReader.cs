using System.Text;

namespace Munduruku.ImportApi.Configuration;

/// <summary>
/// Leitor simples de arquivos .env com suporte a valores multilinha entre aspas simples ou duplas
/// (como FIREBASE_KEY_JSON / FIREBASE_KEY_JSON_HML no projeto Python existente).
/// </summary>
public static class DotEnvReader
{
    public static Dictionary<string, string> ReadFile(string filePath)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (!File.Exists(filePath))
        {
            return result;
        }

        var content = File.ReadAllText(filePath, Encoding.UTF8);
        return Parse(content);
    }

    public static Dictionary<string, string> Parse(string content)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var i = 0;
        var length = content.Length;

        while (i < length)
        {
            // Pula espaços e quebras de linha
            while (i < length && (content[i] == '\r' || content[i] == '\n' || content[i] == ' ' || content[i] == '\t'))
            {
                i++;
            }

            if (i >= length)
            {
                break;
            }

            // Comentário
            if (content[i] == '#')
            {
                while (i < length && content[i] != '\n')
                {
                    i++;
                }
                continue;
            }

            // Lê a chave
            var keyStart = i;
            while (i < length && content[i] != '=' && content[i] != '\n' && content[i] != '\r')
            {
                i++;
            }

            if (i >= length || content[i] != '=')
            {
                while (i < length && content[i] != '\n')
                {
                    i++;
                }
                continue;
            }

            var key = content[keyStart..i].Trim();
            i++; // pula '='

            while (i < length && (content[i] == ' ' || content[i] == '\t'))
            {
                i++;
            }

            if (i >= length)
            {
                if (!string.IsNullOrEmpty(key))
                {
                    result[key] = string.Empty;
                }
                break;
            }

            string value;
            if (content[i] == '\'' || content[i] == '"')
            {
                var quote = content[i];
                i++; // pula aspa de abertura
                var sb = new StringBuilder();

                while (i < length && content[i] != quote)
                {
                    if (quote == '"' && content[i] == '\\' && i + 1 < length && content[i + 1] == '"')
                    {
                        sb.Append('"');
                        i += 2;
                        continue;
                    }

                    sb.Append(content[i]);
                    i++;
                }

                if (i < length && content[i] == quote)
                {
                    i++; // pula aspa de fechamento
                }

                // Consome resto da linha
                while (i < length && content[i] != '\n')
                {
                    i++;
                }

                value = sb.ToString();
            }
            else
            {
                var valStart = i;
                while (i < length && content[i] != '\n' && content[i] != '\r')
                {
                    i++;
                }

                value = content[valStart..i].Trim();
            }

            if (!string.IsNullOrEmpty(key))
            {
                result[key] = value;
            }
        }

        return result;
    }
}

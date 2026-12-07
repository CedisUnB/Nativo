namespace Munduruku.ImportApi.Configuration;

/// <summary>
/// Localiza arquivos de configuração (.env ou credenciais) a partir de caminhos explícitos
/// ou subindo diretórios até encontrar ".env" ou "api/.env".
/// </summary>
public static class EnvFileLocator
{
    public static string? ResolverCaminhoArquivo(string path)
    {
        if (Path.IsPathRooted(path))
        {
            return File.Exists(path) ? path : null;
        }

        var fromCwd = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), path));
        if (File.Exists(fromCwd))
        {
            return fromCwd;
        }

        var fromBase = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, path));
        return File.Exists(fromBase) ? fromBase : null;
    }

    public static string? ResolverCaminhoEnvFile(params string?[] explicitPaths)
    {
        foreach (var explicitPath in explicitPaths)
        {
            if (string.IsNullOrWhiteSpace(explicitPath))
            {
                continue;
            }

            var resolved = ResolverCaminhoArquivo(explicitPath);
            if (resolved is not null)
            {
                return resolved;
            }
        }

        string[] bases = [Directory.GetCurrentDirectory(), AppContext.BaseDirectory];
        foreach (var startDir in bases)
        {
            var dir = new DirectoryInfo(startDir);
            for (var depth = 0; depth < 10 && dir is not null; depth++)
            {
                var localEnv = Path.Combine(dir.FullName, ".env");
                if (File.Exists(localEnv))
                {
                    return localEnv;
                }

                var pythonApiEnv = Path.Combine(dir.FullName, "api", ".env");
                if (File.Exists(pythonApiEnv))
                {
                    return pythonApiEnv;
                }

                dir = dir.Parent;
            }
        }

        return null;
    }
}

namespace Vistex.Api;

internal static class EnvLoader
{
    public static void LoadRepoDotEnv()
    {
        var candidates = new[]
        {
            Path.Combine(Directory.GetCurrentDirectory(), ".env"),
            Path.Combine(Directory.GetCurrentDirectory(), "../../.env"),
            Path.Combine(AppContext.BaseDirectory, "../../../../.env")
        };

        foreach (var path in candidates.Select(Path.GetFullPath).Distinct())
        {
            if (!File.Exists(path))
            {
                continue;
            }

            foreach (var rawLine in File.ReadAllLines(path))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#'))
                {
                    continue;
                }

                var eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }

                var key = line[..eq].Trim();
                var value = line[(eq + 1)..].Trim().Trim('"');
                if (string.IsNullOrEmpty(key))
                {
                    continue;
                }

                Environment.SetEnvironmentVariable(key, value);
            }

            return;
        }
    }
}

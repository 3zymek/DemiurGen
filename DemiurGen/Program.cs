using System.Text.Json;
using System.Text.Json.Serialization;

namespace demiur;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Contains("--help") || args.Contains("-h"))
        {
            Console.WriteLine("DemiurGen --config <file> [--root <directory>]");
            return 0;
        }

        try
        {
            var (configPath, root) = ReadArguments(args);
            var (config, types) = LoadConfiguration(configPath);

            new Pipeline(root, config, new TypeRegistry(types)).Run();
            return 0;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or JsonException
                or InvalidOperationException or ArgumentException or SourceException)
        {
            Console.Error.WriteLine($"DemiurGen: {exception.Message}");
            return 1;
        }
    }

    private static (string ConfigPath, string Root) ReadArguments(string[] args)
    {
        string configPath = "ConfigFiles/Config.json";
        string root = Directory.GetCurrentDirectory();

        for (int i = 0; i < args.Length; i++)
        {
            string option = args[i];

            if (option != "--config" && option != "--root")
            {
                throw new ArgumentException($"Unknown option '{option}'. Use --help.");
            }

            if (++i >= args.Length)
            {
                throw new ArgumentException($"Missing value for {option}.");
            }

            if (option == "--config")
            {
                configPath = args[i];
            }
            else
            {
                root = args[i];
            }
        }

        return (Path.GetFullPath(configPath), Path.GetFullPath(root));
    }

    private static (ConfigFile Config, TypesFile Types) LoadConfiguration(string path)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            AllowTrailingCommas = true
        };

        options.Converters.Add(new JsonStringEnumConverter());

        var config = ReadJson<ConfigFile>(path, options);

        if (config.TypesFile == null)
        {
            return (config, new TypesFile());
        }

        string typesPath = Path.GetFullPath(config.TypesFile, Path.GetDirectoryName(path)!);
        return (config, ReadJson<TypesFile>(typesPath, options));
    }

    private static T ReadJson<T>(string path, JsonSerializerOptions options)
    {
        return JsonSerializer.Deserialize<T>(File.ReadAllText(path), options)
            ?? throw new InvalidOperationException($"Configuration '{path}' is empty.");
    }
}

namespace demiur;

internal sealed record SupportedMacros
{
    public required string ClassMacro { get; init; }
    public required string PropertyMacro { get; init; }
    public required string FunctionMacro { get; init; }
    public string GeneratedBodyMacro { get; init; } = "";
    public string ClassExtensionsMacro { get; init; } = "";
}

internal sealed record ParserConfig
{
    public required SupportedMacros Macros { get; init; }

    public List<string> TokensToIgnore { get; init; } = [];
    public List<string> EndsWithToIgnore { get; init; } = [];
    public List<string> StartsWithToIgnore { get; init; } = [];
}

internal enum SearchMethod
{
    Recursive,
    NonRecursive
}

internal enum GeneratorMode
{
    PerClass,
    PerFile,
    Single
}

internal sealed record GeneratorInput
{
    public string SearchPath { get; init; } = ".";
    public SearchMethod SearchMethod { get; init; } = SearchMethod.Recursive;
    public List<string> Extensions { get; init; } = [".hpp", ".h"];
}

internal sealed record GeneratorOutput
{
    public string Path { get; init; } = ".";
    public GeneratorMode Mode { get; init; } = GeneratorMode.PerFile;
    public string? Filename { get; init; }
}

internal sealed record GeneratorConfig
{
    public required string Name { get; init; }
    public required string Template { get; init; }

    public GeneratorInput Input { get; init; } = new();
    public GeneratorOutput Output { get; init; } = new();
    public Dictionary<string, List<string>> Contents { get; init; } = new();
    public Dictionary<string, SwitchConfig> Switches { get; init; } = new();
}

internal sealed record SwitchConfig
{
    public required string Key { get; init; }
    public Dictionary<string, List<string>> Cases { get; init; } = new();
    public List<string>? Default { get; init; }
}

internal sealed record ConfigFile
{
    public required ParserConfig Parser { get; init; }
    public string? TypesFile { get; init; }

    public Dictionary<string, List<string>> Templates { get; init; } = new();
    public Dictionary<string, string> Defaults { get; init; } = new();
    public Dictionary<string, List<string>> Metadata { get; init; } = new();
    public List<GeneratorConfig> Generators { get; init; } = [];
}

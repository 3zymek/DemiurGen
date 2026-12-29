namespace demiur;

internal sealed record TypesFile
{
    public Dictionary<string, TypeDeclaration> Types { get; init; } = new();
}

internal sealed record TypeDeclaration
{
    public string Kind { get; init; } = "";
    public List<VariableDeclaration> Variables { get; init; } = [];
    public List<FunctionDeclaration> Functions { get; init; } = [];
}

internal sealed record VariableDeclaration
{
    public required string Name { get; init; }
    public required string Type { get; init; }
    public string? DefaultValue { get; init; }
}

internal sealed record FunctionDeclaration
{
    public required string Name { get; init; }
    public required string ReturnType { get; init; }
    public List<VariableDeclaration> Parameters { get; init; } = [];
}

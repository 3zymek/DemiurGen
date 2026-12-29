namespace demiur;

internal sealed record FieldInfo(
    string TypeName,
    string Name,
    Dictionary<string, string> Arguments);

internal sealed record FunctionInfo(
    string ReturnType,
    string Name,
    List<VariableDeclaration> Parameters,
    Dictionary<string, string> Arguments);

internal sealed record ClassInfo(
    string Name,
    string Namespace,
    Dictionary<string, string> Arguments,
    List<FieldInfo> Fields,
    List<FunctionInfo> Functions)
{
    public string QualifiedName => string.IsNullOrEmpty(Namespace) ? Name : Namespace + "::" + Name;
}

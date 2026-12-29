using System.Text.RegularExpressions;

namespace demiur;

internal sealed class TypeRegistry(TypesFile declarations)
{
    public (string Name, TypeDeclaration Declaration) Find(string spelling)
    {
        if (declarations.Types.TryGetValue(spelling, out var exact))
        {
            return (spelling, exact);
        }

        string name = Regex.Replace(spelling, @"\b(const|volatile)\b", "").Trim();
        name = name.TrimEnd(' ', '*', '&');

        if (declarations.Types.TryGetValue(name, out var declaration))
        {
            return (name, declaration);
        }

        throw new InvalidOperationException($"Type '{spelling}' is not declared in the types file.");
    }
}

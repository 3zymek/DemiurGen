namespace demiur;

internal sealed class Generator(ConfigFile config, TypeRegistry types, GeneratorConfig definition)
{
    public string Name => definition.Name;

    public string Render(IReadOnlyList<ClassInfo> classes, string source)
    {
        if (!config.Templates.TryGetValue(definition.Template, out var template))
        {
            throw new InvalidOperationException($"Generator '{Name}': unknown template '{definition.Template}'.");
        }

        return new TemplateRenderer(config, types, definition, classes, source)
            .Render(string.Join("\n", template));
    }
}

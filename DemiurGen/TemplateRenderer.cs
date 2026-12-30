using System.Text.RegularExpressions;

namespace demiur;

internal sealed record RenderContext(
    ClassInfo? Class = null,
    FieldInfo? Field = null,
    FunctionInfo? Function = null,
    VariableDeclaration? Variable = null)
{
    public string? TypeName => Variable?.Type ?? Field?.TypeName ?? Function?.ReturnType;
}

internal sealed class TemplateRenderer(
    ConfigFile config,
    TypeRegistry types,
    GeneratorConfig generator,
    IReadOnlyList<ClassInfo> classes,
    string source)
{
    private static readonly Regex Placeholder = new(@"\{([A-Za-z_][A-Za-z_0-9.]*)\}", RegexOptions.Compiled);

    public string Render(string template)
    {
        RenderContext context = new(Class: classes.Count == 1 ? classes[0] : null);
        return RenderText(template, context, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
    }

    private string RenderText(string text, RenderContext context, HashSet<string> blocks)
    {
        return Placeholder.Replace(text, match =>
        {
            string key = match.Groups[1].Value;
            string value = Resolve(key, context, blocks);
            int lineStart = match.Index == 0 ? 0 : text.LastIndexOf('\n', match.Index - 1) + 1;
            string indent = text[lineStart..match.Index];

            return indent.All(character => character is ' ' or '\t')
                ? value.Replace("\n", "\n" + indent)
                : value;
        });
    }

    private string Resolve(string key, RenderContext context, HashSet<string> blocks)
    {
        string? value = ResolveValue(key, context) ?? ResolveCollection(key, context, blocks);

        if (value != null)
        {
            return value;
        }

        if (key.StartsWith("Type.", StringComparison.OrdinalIgnoreCase) && context.TypeName != null)
        {
            return RenderType(key, context, blocks);
        }

        if (TryResolveArgument(key, context, out string? argument))
        {
            return argument!;
        }

        if (TryResolveMacro(key, out string? macro))
        {
            return macro!;
        }

        if (key.StartsWith("Switch.", StringComparison.OrdinalIgnoreCase))
        {
            return RenderSwitch(key["Switch.".Length..], context, blocks);
        }

        if (config.Defaults.TryGetValue(key, out string? defaultValue))
        {
            return RenderDefault(key, defaultValue, context, blocks);
        }

        if (config.Metadata.TryGetValue(key, out var metadata))
        {
            return string.Join("\n", metadata);
        }

        if (generator.Contents.ContainsKey(key))
        {
            return RenderBlock(key, context, blocks);
        }

        throw new InvalidOperationException($"Generator '{generator.Name}': unknown placeholder '{key}'.");
    }

    private string RenderSwitch(string name, RenderContext context, HashSet<string> blocks)
    {
        if (!generator.Switches.TryGetValue(name, out var selection))
        {
            throw new InvalidOperationException($"Generator '{generator.Name}': unknown switch '{name}'.");
        }

        var nestedBlocks = new HashSet<string>(blocks, StringComparer.OrdinalIgnoreCase);

        if (!nestedBlocks.Add("switch:" + name))
        {
            throw new InvalidOperationException($"Generator '{generator.Name}': recursive switch '{name}'.");
        }

        string key = RenderText(selection.Key, context, nestedBlocks);

        if (!selection.Cases.TryGetValue(key, out var lines))
        {
            lines = selection.Default;
        }

        if (lines == null)
        {
            throw new InvalidOperationException(
                $"Generator '{generator.Name}': switch '{name}' has no case for '{key}' or default.");
        }

        return RenderText(string.Join("\n", lines), context, nestedBlocks);
    }

    private string RenderDefault(string key, string value, RenderContext context, HashSet<string> blocks)
    {
        var nestedBlocks = new HashSet<string>(blocks, StringComparer.OrdinalIgnoreCase);
        string entry = "default:" + key;

        if (!nestedBlocks.Add(entry))
        {
            throw new InvalidOperationException($"Generator '{generator.Name}': recursive default '{key}'.");
        }

        return RenderText(value, context, nestedBlocks);
    }

    private string? ResolveValue(string key, RenderContext context)
    {
        return key.ToLowerInvariant() switch
        {
            "sourcefile" => source.Replace('\\', '/'),
            "sourcename" => Path.GetFileNameWithoutExtension(source),
            "classname" => context.Class?.Name,
            "qualifiedname" => context.Class?.QualifiedName,
            "namespace" => context.Class?.Namespace,
            "fieldname" => context.Field?.Name,
            "fieldtype" => context.Field?.TypeName,
            "functionname" => context.Function?.Name,
            "returntype" => context.Function?.ReturnType,
            "variablename" => context.Variable?.Name,
            "variabletype" => context.Variable?.Type,
            "defaultvalue" when context.Variable != null => context.Variable.DefaultValue ?? "",
            _ => null
        };
    }

    private string? ResolveCollection(string key, RenderContext context, HashSet<string> blocks)
    {
        return key.ToLowerInvariant() switch
        {
            "classes" => string.Join("\n", classes.Select(item =>
                RenderBlock("class", new RenderContext(Class: item), blocks))),

            "fields" when context.Class != null => string.Join("\n", context.Class.Fields.Select(item =>
                RenderBlock("field", new RenderContext(Class: context.Class, Field: item), blocks))),

            "functions" when context.Class != null => string.Join("\n", context.Class.Functions.Select(item =>
                RenderBlock("function", new RenderContext(Class: context.Class, Function: item), blocks))),

            "parameters" when context.Function != null => string.Join("\n", context.Function.Parameters.Select(item =>
                RenderBlock("parameter", new RenderContext(
                    Class: context.Class, Function: context.Function, Variable: item), blocks))),

            _ => null
        };
    }

    private string RenderType(string key, RenderContext context, HashSet<string> blocks)
    {
        var (name, declaration) = types.Find(context.TypeName!);

        return key.ToLowerInvariant() switch
        {
            "type.name" => name,
            "type.kind" => declaration.Kind,
            "type.variables" => string.Join("\n", declaration.Variables.Select(variable =>
                RenderBlock("variable", new RenderContext(Class: context.Class, Variable: variable), blocks))),
            "type.functions" => string.Join("\n", declaration.Functions.Select(function =>
                RenderBlock("function", new RenderContext(
                    Class: context.Class,
                    Function: new FunctionInfo(function.ReturnType, function.Name, function.Parameters, new())), blocks))),
            _ => throw new InvalidOperationException($"Unknown type placeholder '{key}'.")
        };
    }

    private string RenderBlock(string name, RenderContext context, HashSet<string> blocks)
    {
        if (!generator.Contents.TryGetValue(name, out var lines))
        {
            throw new InvalidOperationException($"Generator '{generator.Name}': missing content block '{name}'.");
        }

        var nestedBlocks = new HashSet<string>(blocks, StringComparer.OrdinalIgnoreCase);

        if (!nestedBlocks.Add(name))
        {
            throw new InvalidOperationException($"Generator '{generator.Name}': recursive block '{name}'.");
        }

        return RenderText(string.Join("\n", lines), context, nestedBlocks);
    }

    private static bool TryResolveArgument(string key, RenderContext context, out string? value)
    {
        value = null;
        int separator = key.IndexOf('.');

        if (separator < 0)
        {
            return false;
        }

        string name = key[(separator + 1)..];
        var arguments = key[..separator].ToLowerInvariant() switch
        {
            "classargs" => context.Class?.Arguments,
            "fieldargs" => context.Field?.Arguments,
            "functionargs" => context.Function?.Arguments,
            _ => null
        };

        return arguments != null && arguments.TryGetValue(name, out value);
    }

    private bool TryResolveMacro(string key, out string? value)
    {
        var macros = config.Parser.Macros;
        value = key.ToLowerInvariant() switch
        {
            "parser.macros.class_macro" => macros.ClassMacro,
            "parser.macros.property_macro" => macros.PropertyMacro,
            "parser.macros.function_macro" => macros.FunctionMacro,
            "parser.macros.generated_body_macro" => macros.GeneratedBodyMacro,
            "parser.macros.class_extensions_macro" => macros.ClassExtensionsMacro,
            _ => null
        };

        return value != null;
    }
}

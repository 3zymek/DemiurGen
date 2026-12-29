using System.Text;

namespace demiur;

internal sealed class Pipeline(string rootDir, ConfigFile config, TypeRegistry types)
{
    private readonly string root = Path.GetFullPath(rootDir);
    private readonly Dictionary<string, string> outputs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<ClassInfo>> parsedFiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Tokenizer tokenizer = new(config.Parser);
    private readonly Parser parser = new(config.Parser.Macros);

    public void Run()
    {
        ValidateGeneratorNames();

        foreach (var definition in config.Generators)
        {
            PlanGenerator(definition);
        }

        int changed = WriteOutputs();
        Console.WriteLine($"DemiurGen: {outputs.Count} output(s), {changed} updated.");
    }

    private void ValidateGeneratorNames()
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);

        foreach (var definition in config.Generators)
        {
            if (!names.Add(definition.Name))
            {
                throw new InvalidOperationException($"Duplicate generator '{definition.Name}'.");
            }
        }
    }

    private void PlanGenerator(GeneratorConfig definition)
    {
        Generator generator = new(config, types, definition);
        List<ClassInfo> allClasses = [];

        foreach (string file in FindFiles(definition))
        {
            var classes = ParseFile(file);

            if (classes.Count == 0)
            {
                continue;
            }

            string source = Path.GetRelativePath(root, file);
            allClasses.AddRange(classes);

            switch (definition.Output.Mode)
            {
                case GeneratorMode.PerFile:
                    PlanOutput(definition, generator, classes, source, Path.GetFileNameWithoutExtension(file));
                    break;

                case GeneratorMode.PerClass:
                    foreach (var item in classes)
                    {
                        PlanOutput(definition, generator, [item], source, item.Name);
                    }

                    break;
            }
        }

        if (definition.Output.Mode == GeneratorMode.Single)
        {
            PlanOutput(definition, generator, allClasses, "", definition.Name);
        }
    }

    private IEnumerable<string> FindFiles(GeneratorConfig definition)
    {
        string input = Path.GetFullPath(definition.Input.SearchPath, root);

        if (!Directory.Exists(input))
        {
            throw new DirectoryNotFoundException($"Generator '{definition.Name}': {input}");
        }

        var extensions = new HashSet<string>(
            definition.Input.Extensions.Select(extension => extension.StartsWith('.') ? extension : "." + extension),
            StringComparer.OrdinalIgnoreCase);

        SearchOption search = definition.Input.SearchMethod == SearchMethod.Recursive
            ? SearchOption.AllDirectories
            : SearchOption.TopDirectoryOnly;

        return Directory.EnumerateFiles(input, "*", search)
            .Where(file => extensions.Contains(Path.GetExtension(file)))
            .Where(file => !Path.GetFileName(file).Contains(".generated.", StringComparison.OrdinalIgnoreCase))
            .OrderBy(file => file, StringComparer.Ordinal);
    }

    private List<ClassInfo> ParseFile(string file)
    {
        if (parsedFiles.TryGetValue(file, out var classes))
        {
            return classes;
        }

        string source = Path.GetRelativePath(root, file);
        var tokens = tokenizer.Tokenize(File.ReadAllText(file), source);

        classes = parser.Parse(tokens);
        parsedFiles.Add(file, classes);

        return classes;
    }

    private void PlanOutput(
        GeneratorConfig definition,
        Generator generator,
        IReadOnlyList<ClassInfo> classes,
        string source,
        string name)
    {
        string directory = Path.GetFullPath(definition.Output.Path, root);
        string filename = definition.Output.Filename ?? "{Name}.generated.hpp";
        string className = classes.Count == 1 ? classes[0].Name : name;

        filename = filename.Replace("{Name}", name, StringComparison.Ordinal)
            .Replace("{ClassName}", className, StringComparison.Ordinal)
            .Replace("{SourceName}", Path.GetFileNameWithoutExtension(source), StringComparison.Ordinal);

        string target = Path.GetFullPath(filename, directory);
        string relative = Path.GetRelativePath(directory, target);

        if (Path.IsPathRooted(relative) || relative == ".."
            || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Output filename escapes output directory: {filename}");
        }

        string content = generator.Render(classes, source).TrimEnd('\r', '\n') + "\n";

        if (!outputs.TryAdd(target, content))
        {
            throw new InvalidOperationException($"Multiple outputs target '{target}'. Set a distinct output path or filename.");
        }
    }

    private int WriteOutputs()
    {
        int changed = 0;

        foreach (var (path, content) in outputs)
        {
            if (File.Exists(path) && File.ReadAllText(path) == content)
            {
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content, new UTF8Encoding(false));

            changed++;
        }

        return changed;
    }
}

# DemiurGen

DemiurGen is a .NET 10 code generator for annotated C++ headers. Input selection, annotation names, output paths and generated code are configured in JSON. The executable uses the .NET base libraries and has no NuGet package dependencies.

## Run

From the repository root

~~~powershell
dotnet build DemiurGen.slnx
dotnet run --project DemiurGen -- --config ConfigFiles/Config.json --root Examples
./Tests/Integration.ps1
~~~

The example generates headers in Examples/generated. Repeated runs leave unchanged files untouched.

## Configuration

The optional --config argument selects a JSON file. Its default is ConfigFiles/Config.json relative to the working directory. The optional --root argument sets the base directory for generator input and output paths. It defaults to the working directory.

- types_file points to a separate type declaration file, relative to the main configuration.
- metadata maps names to arrays of text lines. defaults maps placeholder names to strings.
- parser.macros names the C++ annotations. The parser also accepts tokens_to_ignore, ends_with_to_ignore and starts_with_to_ignore lists for identifiers.
- templates maps template names to arrays of lines.
- generators lists the generators. Each has a name, input, output, template and contents.

Input search_path selects a directory. search_method accepts recursive or nonrecursive. extensions filters file extensions. Files with .generated. in their names are excluded.

Output path selects a directory. mode accepts perclass, perfile or single. The optional filename supports {Name}, {ClassName} and {SourceName}. Its default is {Name}.generated.hpp. In single mode Name is the generator name, in perfile mode it is the source stem, and in perclass mode it is the class name.

## Type declarations

The types file describes names and signatures. It contains no generation rules. The following example declares a structure and a function parameter

~~~json
{
  "types": {
    "float": { "kind": "primitive" },
    "void": { "kind": "primitive" },
    "Vector": {
      "kind": "struct",
      "variables": [
        { "name": "x", "type": "float" }
      ],
      "functions": [
        {
          "name": "Scale",
          "return_type": "void",
          "parameters": [
            { "name": "factor", "type": "float", "default_value": "1.0f" }
          ]
        }
      ]
    }
  }
}
~~~

Type names are case-sensitive. kind is a descriptive string. Variables and functions are optional lists. The registry first looks up the exact spelling, then tries the base name after removing const, volatile and trailing pointer or reference markers. Types are looked up when a Type placeholder is used.

## Templates

A generator's contents contains named blocks, each an array of lines. The example templates reference the file block. Blocks can reference other blocks.

| Placeholder | Meaning |
| --- | --- |
| {Classes} | Render the class block for each source class |
| {Fields} | Render the field block for each annotated field |
| {Functions} | Render the function block for each annotated function |
| {ClassName}, {QualifiedName}, {Namespace} | Source class identity |
| {FieldName}, {FieldType} | Source field declaration |
| {FunctionName}, {ReturnType} | Current function signature |
| {Parameters} | Render the parameter block for each function parameter |
| {VariableName}, {VariableType}, {DefaultValue} | Current variable or parameter |
| {Type.Name}, {Type.Kind} | Declaration of the current field, variable or return type |
| {Type.Variables} | Render the variable block for the current type |
| {Type.Functions} | Render the function block for the current type |
| {ClassArgs.Name}, {FieldArgs.Name}, {FunctionArgs.Name} | Annotation arguments |
| {parser.macros.class_macro} | Configured annotation name |

Metadata and default names can also be used as placeholders. A default such as ClassArgs.DisplayName supplies a value when the annotation argument is absent. Defaults and metadata are matched by their configured names.

Class identity is available directly in the file block when there is exactly one class. For multiple classes use the Classes block. Inserted values are not automatically escaped for C++ string literals.

Unknown placeholders, recursive blocks and duplicate output paths produce errors before output files are written. Existing outputs are overwritten when their content changes. Obsolete files are not automatically deleted.

## C++ parsing

The parser handles annotated classes and structs, namespace blocks, fields and member functions with named parameters. Annotation arguments use Name = value or bare flags. The tokenizer skips comments and preprocessor directives.

The parser does not expand macros, evaluate conditional compilation, resolve aliases or implement the full C++ grammar. Complex declarators and expressions may require extensions.

## Layout

- DemiurGen/Parsing contains tokenization and declaration parsing.
- DemiurGen/TemplateRenderer.cs expands blocks and placeholders.
- DemiurGen/TypeDeclarations.cs and TypeRegistry.cs describe and resolve types.
- DemiurGen/Pipeline.cs discovers inputs, plans outputs and writes files.
- ConfigFiles contains example configuration and type declarations.
- Examples and Tests contain sample inputs and integration checks.
- Legacy preserves historical code outside the build.

# DemiurGen

DemiurGen is a C++ code generator written in C# for .NET 10. It reads annotated headers, passes information into JSON templates, and writes generated files. It was created with LumEngine in mind. It requires no NuGet packages.

## How it works

1. Configuration specifies input directories and annotation macros.
2. The tokenizer and parser read classes, fields, functions, and macro arguments from C++.
3. The generator renders text blocks from the configuration, substituting parser data.
4. The pipeline writes output files. Files with unchanged content remain untouched.

Collection names and basic rendering operations are defined in C#. Configuration selects their usage and the content of the generated code. Adding a new kind of data or iteration currently requires extending the program.

## Building and running

The .NET 10 SDK is required. From the repository directory

~~~powershell
dotnet build DemiurGen.slnx
dotnet run --project DemiurGen -- --config ConfigFiles/Config.json --root Examples
~~~

The example writes files to Examples/generated. You can run integration tests via

~~~powershell
./Tests/Integration.ps1
~~~

### Program arguments

| Argument | Meaning |
| --- | --- |
| `--config <file>` | Path to the main JSON. Default: ConfigFiles/Config.json. |
| `--root <directory>` | Base directory for generator inputs and outputs. Default: current working directory. |
| `--help` or `-h` | Displays help. |

Paths given in arguments are resolved relative to the current working directory. --root does not change the location of the --config file.

~~~powershell
dotnet run --project DemiurGen -- --root ../../LumEngine --config ConfigFiles/Config.json
~~~

--project specifies the project for the dotnet tool. Arguments after the -- separator are received by DemiurGen.

### Running a published DLL

~~~powershell
dotnet publish DemiurGen -c Release -o ./publish
dotnet ./publish/DemiurGen.dll --config ./ConfigFiles/Config.json --root ../../LumEngine
~~~

When moving the program, copy the entire contents of publish, including runtimeconfig.json and deps.json. Running a framework-dependent build requires the appropriate .NET 10 runtime. When running the DLL, neither --project nor the -- separator is used.

## CMake integration

The example below assumes the published program files are located in tools/DemiurGen and the configuration lies next to the DLL.

~~~cmake
set(DEMIUR_ROOT_DIR "${CMAKE_SOURCE_DIR}/LumEngine")
set(DEMIUR_CONFIG_FILE "${CMAKE_SOURCE_DIR}/tools/DemiurGen/Config.json")
set(DEMIUR_DLL "${CMAKE_SOURCE_DIR}/tools/DemiurGen/DemiurGen.dll")

find_program(DOTNET_EXECUTABLE dotnet REQUIRED)

add_custom_target(RunDemiurGen ALL
    COMMAND "${DOTNET_EXECUTABLE}" "${DEMIUR_DLL}"
        --config "${DEMIUR_CONFIG_FILE}"
        --root "${DEMIUR_ROOT_DIR}"
    COMMENT "Running DemiurGen..."
    VERBATIM
)

# After creating the engine target
add_dependencies(LumEngine RunDemiurGen)
~~~

Each argument is passed separately. The dependency ensures the generator runs before compiling the LumEngine target. If headers use other targets, they must also have the appropriate dependency. The ALL target runs the generator on every build that includes this target.

## Configuration

The starting point is ConfigFiles/Config.json.

| Section | Role |
| --- | --- |
| types_file | Optional path to the JSON type declarations catalog, relative to the config file. |
| metadata | Names and arrays of text lines available in templates. |
| defaults | Default placeholder values. Keys are matched as written in the configuration. |
| parser.macros | Macro names used by the parser and available in templates. |
| templates | Named input templates, stored as arrays of lines. |
| generators | List of generators with their own inputs, outputs, and contents blocks. |

### Generator and output files

~~~json
{
  "name": "component_registry",
  "input": {
    "search_path": "engine",
    "search_method": "recursive",
    "extensions": [".hpp", ".h"]
  },
  "output": {
    "path": "generated",
    "mode": "single",
    "filename": "ComponentRegistry.generated.hpp"
  },
  "template": "header",
  "contents": {
    "file": [
      "{preamble}",
      "#pragma once",
      "inline constexpr const char* ComponentNames[] = {",
      "    {Classes}",
      "    nullptr",
      "};"
    ],
    "class": ["\"{QualifiedName}\","]
  }
}
~~~

The header template in the main templates section can contain ["{file}"], and metadata.preamble can contain a comment line. search_path and output.path are calculated relative to --root. search_method accepts recursive or nonrecursive. Files containing .generated. in their name are skipped during scanning.

| output.mode | Result | Value of {Name} |
| --- | --- | --- |
| perclass | A file for each class | Class name |
| perfile | A file for each source containing classes | Source file name without extension |
| single | One file for all found classes | Generator name |

The default filename is {Name}.generated.hpp. You set the extension via filename, for example {Name}.generated.cpp. A separate output.extension field is not supported. {Name}, {ClassName}, and {SourceName} are available in filename. With multiple classes, {ClassName} takes the value of {Name}. For single, {SourceName} is empty.

### Macros and custom arguments

You choose macro names in parser.macros. Values contain the name without parentheses.

~~~json
"macros": {
  "class_macro": "LUM_CLASS",
  "property_macro": "LUM_PROPERTY",
  "function_macro": "LUM_FUNCTION",
  "generated_body_macro": "LUM_GENERATED_BODY",
  "class_extensions_macro": "LUM_CLASS_EXTENSIONS"
}
~~~

Annotation arguments can have arbitrary names. The parser reads assignments and standalone flags.

~~~cpp
LUM_CLASS(DisplayName = "Point Light", Category = "Lighting")
struct PointLight {
    LUM_PROPERTY(MinVal = 0.0f, MaxVal = 100.0f)
    float mIntensity;

    LUM_FUNCTION()
    void Update(float deltaTime);
};
~~~

In templates, use {ClassArgs.Category}, {FieldArgs.MinVal}, and {FunctionArgs.Nazwa}. Annotation argument names are compared case-insensitively. A flag without an assignment receives the text true. Quoted values are decoded by the tokenizer.

Default values can be declared in defaults

~~~json
"defaults": {
  "ClassArgs.Category": "General",
  "FieldArgs.MinVal": "0.0f",
  "FieldArgs.MaxVal": "1.0f"
}
~~~

An argument from C++ takes precedence. If it is missing, the renderer looks for a default value under the full placeholder key. Without a value and without a default definition, using the placeholder will end in an error.

Default values can contain placeholders. They are expanded in the context where they are used.

~~~json
"defaults": {
  "ClassArgs.DisplayName": "{ClassName}",
  "FieldArgs.DisplayName": "{FieldName}",
  "FieldArgs.QualifiedName": "{ClassName}.{FieldArgs.DisplayName}"
}
~~~

For `PointLight` and `mIntensity`, `{FieldArgs.QualifiedName}` expands to `PointLight.mIntensity` when no annotation overrides these defaults. Defaults may reference other defaults. Circular references produce an error. Values supplied directly in annotations are inserted as text.

For a field, you can prepare a contents.field block

~~~json
"field": [
  "RegisterField(\"{FieldName}\", {FieldArgs.MinVal}, {FieldArgs.MaxVal});"
]
~~~

The block rendered by {Fields} will receive the arguments of the specific field.

### Blocks and placeholders

templates selects the initial text, and the generator's contents contains named blocks. Blocks are arrays of lines. For example, {file} renders contents.file. Indentation before a placeholder at the start of a line is preserved in multi-line output.

| Placeholder | Source and meaning |
| --- | --- |
| {Classes} | Classes found by the parser. Renders the class block for each class. |
| {Fields} | Fields of the current class marked with property_macro. Renders the field block. |
| {Functions} | Functions of the current class marked with function_macro. Renders the function block. |
| {Parameters} | Parameters of the current function. Renders the parameter block. |
| {ClassName}, {QualifiedName}, {Namespace} | Class name, qualified name, and namespace. |
| {FieldName}, {FieldType} | Field name and C++ type representation. |
| {FunctionName}, {ReturnType} | Function name and return type. |
| {VariableName}, {VariableType}, {DefaultValue} | Variable from a type declaration or function parameter. No default value yields empty text. |
| {SourceFile}, {SourceName} | Source path relative to root and file name without extension. |
| {parser.macros.generated_body_macro} | Macro name from configuration. |
| {preamble} | Example value from metadata.preamble. |

{Classes}, {Fields}, {Functions}, and {Parameters} are built-in iteration operations. Their source is C++ parser data. The class, field, function, or parameter block defines the text generated for the element. Class placeholders are available directly in the file when it covers a single class. For multiple classes, use {Classes}.

### Switches

Each generator can declare named switches. A switch expands its key in the current render context, selects the matching case, and renders only that case's lines in the same context. The same mechanism works in class, field, function, parameter, and other blocks.

For example, inside a generator

~~~json
"switches": {
  "class_header": {
    "key": "{ClassArgs.Category}",
    "cases": {
      "Lighting": ["Light: {ClassName}"]
    },
    "default": ["Other: {ClassName}"]
  },
  "field_code": {
    "key": "{FieldArgs.EditorWidget}:{FieldType}",
    "cases": {
      "Default:float32": [
        "ImGui::DragFloat(\"{FieldName}\", &component.{FieldName});"
      ],
      "Ranged:float32": [
        "ImGui::SliderFloat(\"{FieldName}\", &component.{FieldName}, {FieldArgs.MinVal}, {FieldArgs.MaxVal});"
      ]
    }
  }
}
~~~

Reference the switches from the corresponding blocks in `contents`

~~~json
"class": ["{Switch.class_header}", "{Fields}"],
"field": ["{Switch.field_code}"]
~~~

For the field example, set `FieldArgs.EditorWidget` to `Default` in the top-level `defaults` and provide any needed range defaults there. A field annotation can override them. The switch itself has no knowledge of widgets, C++, or ImGui.

Case keys are strings matched exactly, including case. The optional `default` handles unmatched keys. Without it, an unmatched key produces an error. Empty arrays emit no text. Nested switches are supported, and recursive references produce an error. Cases are selected by equality, with no fallthrough or expression evaluation. See `Tests/SwitchConfig.json` for a runnable configuration used by the integration tests.

### Type declarations

Types.json is an optional declaration catalog. You use it when a template needs information about the type of a field, parameter, or return value.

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

kind is descriptive text. variables contains variable names and types, functions contains function signatures, and parameters describes their parameters. Lists are optional. Declarations provide metadata and do not define C++ implementations.

| Placeholder | Meaning |
| --- | --- |
| {Type.Name}, {Type.Kind} | Name and kind of the type in the current context. |
| {Type.Variables} | Renders the variable block for each variable of the type. |
| {Type.Functions} | Renders the function block for each function of the type. |

Type names are case-sensitive. Lookup first checks the exact type representation, then tries to remove const, volatile, and trailing pointer or reference markers. Types are looked up only when using {Type.*}. You do not need to declare every C++ type in the catalog. {FieldType} returns the source type representation without looking it up in the catalog.

## Limitations and errors

- The parser supports a subset of C++ and annotated declarations. It skips comments and preprocessor directives. It does not expand macros, does not interpret conditional compilation, and does not resolve C++ aliases.
- Annotation arguments have no schema or value type checking. Unknown argument names are allowed. Argument syntax and availability of used placeholders are checked.
- Inserted values are not automatically escaped into C++ literals. The template must account for the syntactic context.
- Unknown placeholders, recursive blocks, and output path collisions report errors during planning, before writing results.
- Existing output files are overwritten when content changes. Stale files are not automatically deleted.

## Project structure

- DemiurGen/Parsing — tokenizer, parser, and declaration models.
- DemiurGen/TemplateRenderer.cs — placeholder and block resolution.
- DemiurGen/TypeDeclarations.cs and TypeRegistry.cs — declarations and type lookup.
- DemiurGen/Pipeline.cs — input discovery, planning, and output writing.
- ConfigFiles — sample configuration and type catalog.
- Examples and Tests — sample headers and integration tests.
- Legacy — historical code outside compilation.

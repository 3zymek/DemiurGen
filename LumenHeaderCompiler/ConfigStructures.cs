using lhc;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace demiur;

internal class SupportedMacros {
    public required string class_macro { get; init; }
    public required string property_macro { get; init; }
    public required string function_macro { get; init; }
    public required string generated_body_macro { get; init; }
    public required string class_extensions_macro { get; init; }

    [JsonIgnore]
    public List<string> mAll => [
        class_macro,
        property_macro,
        function_macro,
        generated_body_macro,
        class_extensions_macro
    ];

}

internal record Global(
    Dictionary<string, List<string>> metadata
    );

[JsonConverter( typeof( JsonStringEnumConverter ) )]
public enum SearchMethod {
    Recursive,
    NonRecursive
}

internal record GeneratorInput(
    string search_path,
    SearchMethod search_method,
    List<string> extensions
    );

[JsonConverter( typeof( JsonStringEnumConverter ) )]
public enum GeneratorMode {
    PerClass,
    PerFile
}

internal record GeneratorOutput(
    string path,
    GeneratorMode mode
    );

internal record GeneratorConfig(
    string name,
    GeneratorInput input,
    GeneratorOutput output,
    string template,
    Dictionary<string, List<string>> contents
    );

internal record TemplateConfig(
    Dictionary<string, List<string>> templates
    );

internal record ParserConfig(
    SupportedMacros macros
    );

internal record ConfigFile(
    Global global,
    List<GeneratorConfig> generators,
    TemplateConfig templates,
    ParserConfig parser
    );

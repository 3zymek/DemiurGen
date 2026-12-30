$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$work = Join-Path $repo ('.test-work-' + [Guid]::NewGuid().ToString('N'))
$project = Join-Path $repo 'DemiurGen/DemiurGen.csproj'
$config = Join-Path $repo 'ConfigFiles/Config.json'
function Assert-Condition([bool]$Condition, [string]$Message) {
    if (!$Condition) { throw $Message }
}
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    Copy-Item -LiteralPath (Join-Path $repo 'Examples/engine') -Destination (Join-Path $work 'engine') -Recurse
    & dotnet build $project --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    $dll = Join-Path $repo 'DemiurGen/bin/Debug/net10.0/DemiurGen.dll'
    & dotnet $dll --config $config --root $work
    if ($LASTEXITCODE -ne 0) { throw 'Generation failed' }
    $traits = Join-Path $work 'generated/PointLight.generated.hpp'
    $reflection = Join-Path $work 'generated/PointLight.reflection.generated.hpp'
    $registry = Join-Path $work 'generated/ComponentRegistry.generated.hpp'
    Assert-Condition (Test-Path -LiteralPath $traits) 'Missing traits'
    Assert-Condition ((Get-Content -Raw -LiteralPath $traits).Contains('"point_light"')) 'Incorrect serialization name'
    $ref = Get-Content -Raw -LiteralPath $reflection
    Assert-Condition ($ref.Contains('"mIntensity"') -and $ref.Contains('"mRadius"') -and $ref.Contains('"GetIntensity"')) 'Missing members'
    Assert-Condition ((Get-Content -Raw -LiteralPath $registry).Contains('"lum::PointLight"')) 'Missing qualified name'
    $timestamp = (Get-Item -LiteralPath $traits).LastWriteTimeUtc
    & dotnet $dll --config $config --root $work
    if ($LASTEXITCODE -ne 0) { throw 'Second generation failed' }
    Assert-Condition ((Get-Item -LiteralPath $traits).LastWriteTimeUtc -eq $timestamp) 'Unchanged output was rewritten'
    Set-Content -LiteralPath (Join-Path $work 'engine/Other.hpp') -Value @'
namespace test {
    LUM_CLASS() struct Other {
        LUM_PROPERTY() ExampleVector position;
        LUM_FUNCTION() float Measure(int count = 2);
    };
}
'@
    & dotnet $dll --config $config --root $work
    if ($LASTEXITCODE -ne 0) { throw 'Multiple class generation failed' }
    Assert-Condition ((Get-Content -Raw -LiteralPath $registry).Contains('"test::Other"')) 'Registry did not include second class'
    $custom = Get-Content -Raw -LiteralPath $config | ConvertFrom-Json
    $custom.types_file = Join-Path $repo 'ConfigFiles/Types.json'
    $custom.generators = @($custom.generators | Where-Object { $_.name -eq 'reflection' })
    $contents = $custom.generators[0].contents
    $custom.defaults | Add-Member -NotePropertyName 'FieldArgs.Label' -NotePropertyValue '{ClassName}.{FieldName}'
    $custom.defaults | Add-Member -NotePropertyName 'FieldArgs.QualifiedLabel' -NotePropertyValue '{FieldArgs.Label}'
    $contents.field = @('{FieldName}: {Type.Name} ({Type.Kind})', '{FieldArgs.QualifiedLabel}', '{Type.Variables}', '{Type.Functions}')
    $contents.function = @('{FunctionName} -> {ReturnType} ({Parameters})')
    $contents | Add-Member -NotePropertyName variable -NotePropertyValue @('variable {VariableName}: {VariableType}')
    $contents | Add-Member -NotePropertyName parameter -NotePropertyValue @('{VariableName}: {VariableType} = {DefaultValue}')
    $customPath = Join-Path $work 'custom.json'
    $custom | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $customPath -Encoding utf8
    & dotnet $dll --config $customPath --root $work
    Assert-Condition ($LASTEXITCODE -eq 0) 'Type mapping generation failed'
    Assert-Condition ((Get-Content -Raw -LiteralPath $reflection).Contains('mIntensity: float (primitive)')) 'Type mapping missing'
    Assert-Condition ((Get-Content -Raw -LiteralPath $reflection).Contains('PointLight.mIntensity')) 'Default placeholder expansion missing'
    $other = Get-Content -Raw -LiteralPath (Join-Path $work 'generated/Other.reflection.generated.hpp')
    Assert-Condition ($other.Contains('position: ExampleVector (struct)')) 'Declared type missing'
    Assert-Condition ($other.Contains('variable x: float')) 'Declared variable missing'
    Assert-Condition ($other.Contains('Scale -> void (factor: float = 1.0f)')) 'Declared function parameters missing'
    Assert-Condition ($other.Contains('Measure -> float (count: int = 2)')) 'Source function parameters missing'
    $custom.defaults.'FieldArgs.Label' = '{FieldArgs.QualifiedLabel}'
    $custom | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $customPath -Encoding utf8
    & dotnet $dll --config $customPath --root $work
    Assert-Condition ($LASTEXITCODE -ne 0) 'Recursive defaults should fail'
    $custom.defaults.'FieldArgs.Label' = '{ClassName}.{FieldName}'
    $custom.generators[0].output.filename = 'collision.generated.hpp'
    $custom | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $customPath -Encoding utf8
    & dotnet $dll --config $customPath --root $work
    Assert-Condition ($LASTEXITCODE -ne 0) 'Duplicate output should fail'
    Assert-Condition (!(Test-Path -LiteralPath (Join-Path $work 'generated/collision.generated.hpp'))) 'Collision wrote an output'

    $switchInput = Join-Path $work 'switch-input'
    New-Item -ItemType Directory -Path $switchInput | Out-Null
    Set-Content -LiteralPath (Join-Path $switchInput 'Switch.hpp') -Value @'
LUM_CLASS(Category = "Lighting") struct Light {
    LUM_PROPERTY(EditorWidget = "Ranged", MinVal = 0, MaxVal = 10) float intensity;
    LUM_PROPERTY() float radius;
    LUM_FUNCTION() void Update();
};
LUM_CLASS() struct Entity {};
'@
    $switchConfig = Join-Path $repo 'Tests/SwitchConfig.json'
    & dotnet $dll --config $switchConfig --root $work
    Assert-Condition ($LASTEXITCODE -eq 0) 'Switch generation failed'
    $switchResult = Get-Content -Raw -LiteralPath (Join-Path $work 'generated/Switch.generated.hpp')
    Assert-Condition ($switchResult.Contains('Light: Light')) 'Class switch case missing'
    Assert-Condition ($switchResult.Contains('Other: Entity')) 'Class switch default missing'
    Assert-Condition ($switchResult.Contains('Range intensity 0 10')) 'Field switch case missing'
    Assert-Condition ($switchResult.Contains('Drag radius')) 'Field switch default argument missing'
    Assert-Condition ($switchResult.Contains('Update selected')) 'Function switch case missing'

    $invalidSwitch = Get-Content -Raw -LiteralPath $switchConfig | ConvertFrom-Json
    $invalidSwitch.generators[0].switches.class_header.cases.Lighting = @('{Switch.class_header}')
    $invalidSwitchPath = Join-Path $work 'invalid-switch.json'
    $invalidSwitch | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $invalidSwitchPath -Encoding utf8
    & dotnet $dll --config $invalidSwitchPath --root $work
    Assert-Condition ($LASTEXITCODE -ne 0) 'Recursive switch should fail'

    $invalidSwitch.generators[0].switches.class_header.cases.Lighting = @('Light')
    $invalidSwitch.generators[0].switches.class_header.key = 'Missing'
    $invalidSwitch.generators[0].switches.class_header.PSObject.Properties.Remove('default')
    $invalidSwitch | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $invalidSwitchPath -Encoding utf8
    & dotnet $dll --config $invalidSwitchPath --root $work
    Assert-Condition ($LASTEXITCODE -ne 0) 'Unmatched switch without default should fail'

    Set-Content -LiteralPath (Join-Path $work 'engine/Broken.hpp') -Value 'LUM_CLASS() struct Broken { LUM_PROPERTY() int value;'
    & dotnet $dll --config $config --root $work
    Assert-Condition ($LASTEXITCODE -ne 0) 'Malformed class should fail'
    Write-Host 'Integration tests passed.'
}
finally {
    $resolved = [IO.Path]::GetFullPath($work)
    $prefix = [IO.Path]::GetFullPath((Join-Path $repo '.test-work-'))
    if ($resolved.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $resolved)) {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}

exit 0

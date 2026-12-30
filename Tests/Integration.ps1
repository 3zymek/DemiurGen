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

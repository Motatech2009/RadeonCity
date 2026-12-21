param([string]$OutputDirectory = $PSScriptRoot, [switch]$Verify)

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'Compilador do .NET Framework 4.x x64 não encontrado.'
}
$output = [IO.Directory]::CreateDirectory($OutputDirectory).FullName
$executable = Join-Path $output 'RadeonCity.exe'
$source = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
$references = @('/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll','/reference:System.Web.Extensions.dll','/reference:System.IO.Compression.dll')

$appIcon = Join-Path $PSScriptRoot 'assets\RadeonCity.ico'
$resources = @(
    "/win32manifest:$(Join-Path $PSScriptRoot 'RadeonCity.manifest')",
    "/win32icon:$appIcon",
    "/resource:$appIcon,RadeonCity.App.ico",
    "/resource:$(Join-Path $PSScriptRoot 'assets\hero-sunset.jpg'),RadeonCity.Hero.jpg",
    "/resource:$(Join-Path $PSScriptRoot 'assets\radeon-city-vi.png'),RadeonCity.Logo.png"
)

if ($Verify) {
    $testDirectory = [IO.Directory]::CreateDirectory((Join-Path $output ('validation-' + [Guid]::NewGuid().ToString('N')))).FullName
    $testExecutable = Join-Path $testDirectory 'Tests.exe'
    $testSource = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'tests') -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
    & $compiler /nologo /warn:4 /warnaserror+ /target:exe /platform:x64 /codepage:65001 /main:RadeonCity.Tests "/out:$testExecutable" $references $resources $source $testSource
    if ($LASTEXITCODE -ne 0) { throw "Compilação dos testes falhou com código $LASTEXITCODE." }
    $junctionTarget = [IO.Directory]::CreateDirectory((Join-Path $testDirectory 'junction-target')).FullName
    $junctionPath = Join-Path $testDirectory 'save-junction'
    $linkArguments = @()
    try {
        New-Item -ItemType Junction -Path $junctionPath -Target $junctionTarget | Out-Null
        $linkArguments = @($junctionPath)
    }
    catch {
        Write-Warning "Ambiente sem permissão para criar junção de teste. A verificação de junção será omitida."
    }
    & $testExecutable $testDirectory @linkArguments
    if ($LASTEXITCODE -ne 0) { throw "Verificação falhou com código $LASTEXITCODE." }
}

& $compiler /nologo /warn:4 /warnaserror+ /optimize+ /target:winexe /platform:x64 /codepage:65001 "/out:$executable" $references $resources $source
if ($LASTEXITCODE -ne 0) { throw "Compilação falhou com código $LASTEXITCODE." }
Get-Item -LiteralPath $executable

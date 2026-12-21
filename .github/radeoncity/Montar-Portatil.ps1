param(
    [Parameter(Mandatory = $true)]
    [string]$PacoteSherex2428
)

$ErrorActionPreference = 'Stop'
$base = (Resolve-Path -LiteralPath $PacoteSherex2428).Path
if ((Get-FileHash -LiteralPath $base -Algorithm SHA256).Hash -ne '05F36A19E908CCD51F1E7A74DC1AD8718C5F9EDBE9F9F75AE8AC0ECD27687ED8') {
    throw 'Selecione o ZIP oficial Sherex-AMD-2.4.28-win64.zip.'
}
$runtime = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot 'RUNTIME')).Path
$destino = [IO.Path]::GetFullPath((Join-Path $runtime 'Portable'))
$marcador = Join-Path $PSScriptRoot 'PORTATIL'
if ((Test-Path -LiteralPath $destino) -or (Test-Path -LiteralPath $marcador)) {
    throw 'Esta pasta já tem uma montagem portátil. Para montar outra, extraia uma cópia nova do Radeon City.'
}
$core = Join-Path $runtime 'vodka-radeoncity-0.6.1.exe'
if ((Get-FileHash -LiteralPath $core -Algorithm SHA256).Hash -ne 'E510BE2CD601910BC7CD35AC8B42C72993572AE113C225BC5EAB18EC6C15B84C') {
    throw 'O executável do motor Radeon City não corresponde ao pacote.'
}
$entrada = [IO.Directory]::CreateDirectory((Join-Path $runtime ('preparando-' + [Guid]::NewGuid().ToString('N')))).FullName
if ([IO.Path]::GetDirectoryName($destino) -ne $runtime -or [IO.Path]::GetDirectoryName($entrada) -ne $runtime) {
    throw 'Diretório de montagem inválido.'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$arquivo = [IO.Compression.ZipFile]::OpenRead($base)
try {
    foreach ($item in $arquivo.Entries) {
        $rel = ($item.FullName -split '/', 2)[1]
        if (!$item.Name -or $rel -notmatch '^(D3D12/|fsr/|shader-replace-amd-wide/|pipeline-list/|licencas/[^/]*LICENSE[^/]*\.txt$)') { continue }
        $caminho = [IO.Path]::GetFullPath((Join-Path $entrada $rel))
        if (!$caminho.StartsWith($entrada + '\', [StringComparison]::OrdinalIgnoreCase)) {
            throw 'O ZIP contém um caminho inválido.'
        }
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($caminho)) | Out-Null
        [IO.Compression.ZipFileExtensions]::ExtractToFile($item, $caminho, $false)
    }
} finally {
    $arquivo.Dispose()
}
foreach ($nome in @('D3D12\D3D12Core.dll', 'fsr\amd_fidelityfx_upscaler_dx12.dll', 'shader-replace-amd-wide')) {
    if (!(Test-Path -LiteralPath (Join-Path $entrada $nome))) { throw "Arquivo ausente: $nome" }
}
Copy-Item -LiteralPath $core -Destination $entrada
[IO.Directory]::Move($entrada, $destino)
[IO.File]::WriteAllText($marcador, 'Radeon City Portable')
Write-Host 'Montagem concluída. Abra RadeonCity.exe e selecione a pasta do jogo.'

$ErrorActionPreference = 'Stop'
$version = $env:RC_VERSION
$names = @{
    '0.7.0' = 'RadeonCity_0.7.0_UI_Moderna_RX7600'
    '0.7.1' = 'RadeonCity_0.7.1_Sherex_2.5.28_RX7600'
    '0.7.2' = 'RadeonCity_0.7.2_Windows_RX7600'
    '0.7.3' = 'RadeonCity_0.7.3_Windows_RX7600'
    '0.7.4' = 'RadeonCity_0.7.4_Montagem_Portatil_RX7600'
}
if (!$names.ContainsKey($version)) { throw 'Versão fora da série 0.7.' }
$work = [IO.Directory]::CreateDirectory((Join-Path $env:RUNNER_TEMP 'radeoncity-build')).FullName
$source = Join-Path $env:GITHUB_WORKSPACE "versoes\$version"
$package = [IO.Directory]::CreateDirectory((Join-Path $work ($names[$version]))).FullName
foreach ($name in @('src','tests','assets','build.ps1','RadeonCity.manifest')) {
    Copy-Item -LiteralPath (Join-Path $source $name) -Destination $package -Recurse
}
$baseZip = Join-Path $work 'RadeonCity_0.6.0_RX7600.zip'
Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/Motatech2009/RadeonCity/releases/download/v0.6.0/RadeonCity_0.6.0_RX7600.zip' -OutFile $baseZip
if ((Get-FileHash -LiteralPath $baseZip -Algorithm SHA256).Hash -ne 'A27E7839DAE0E75B990BE8DDC19CC98D107E50F9F9CF01FEEDB9AF1365F4FEF3') {
    throw 'O SHA-256 da base publicada 0.6.0 é diferente.'
}
$unpacked = Join-Path $work 'base'
Expand-Archive -LiteralPath $baseZip -DestinationPath $unpacked
$patches = @(Get-ChildItem -LiteralPath $unpacked -Recurse -File -Filter '0001-radeoncity-0.6.1.patch')
if ($patches.Count -ne 1) { throw 'A base deve conter um patch 0001.' }
$runtime = [IO.Directory]::CreateDirectory((Join-Path $package 'RUNTIME')).FullName
foreach ($file in @('0001-radeoncity-0.6.1.patch','Compilar-Runtime.ps1','LICENCA-GPL-3.0.txt',
                    'LICENCAS-LLVM-MINGW.txt','SherexRuntime_Fontes.zip','vodka-radeoncity-0.6.1.exe')) {
    Copy-Item -LiteralPath (Join-Path $patches[0].Directory.FullName $file) -Destination $runtime
}
if ((Get-FileHash -LiteralPath (Join-Path $runtime 'vodka-radeoncity-0.6.1.exe')).Hash -ne 'E510BE2CD601910BC7CD35AC8B42C72993572AE113C225BC5EAB18EC6C15B84C') {
    throw 'O motor 0.6.1 difere da base.'
}
if ((Get-FileHash -LiteralPath (Join-Path $runtime '0001-radeoncity-0.6.1.patch')).Hash -ne '3B5A8DEA4BA7C2B1FF4A63C26422784901BF7FEF3C971DCCC6BB79FE119F7DB3') {
    throw 'O patch 0001 difere da base.'
}
$verify = Join-Path $work 'validation'
& (Join-Path $package 'build.ps1') -Verify -OutputDirectory $verify
if ($LASTEXITCODE -ne 0) { throw 'A compilação ou os testes falharam.' }
$exe = Join-Path $verify 'RadeonCity.exe'
if ((Get-Item -LiteralPath $exe).VersionInfo.FileVersion -ne ($version + '.0')) {
    throw 'A versão do launcher compilado é diferente.'
}
Copy-Item -LiteralPath $exe -Destination $package
if ($version -eq '0.7.4') {
    Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE '.github\radeoncity\Montar-Portatil.ps1') -Destination $package
}
$guide = Join-Path $env:GITHUB_WORKSPACE ".github\radeoncity\notas\$version.md"
Copy-Item -LiteralPath $guide -Destination (Join-Path $package 'LEIA-PRIMEIRO.md')
$checksum = Join-Path $package 'SHA256.txt'
Get-ChildItem -LiteralPath $package -Recurse -File | Sort-Object FullName | ForEach-Object {
    $path = $_.FullName.Substring($package.Length + 1).Replace('\', '/')
    '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $path
} | Set-Content -LiteralPath $checksum -Encoding ascii
$delivery = [IO.Directory]::CreateDirectory((Join-Path $env:RUNNER_TEMP 'radeoncity-delivery')).FullName
$zip = Join-Path $delivery ($names[$version] + '.zip')
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($package, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)
Get-FileHash -LiteralPath $zip -Algorithm SHA256 | Format-List

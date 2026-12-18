# Monta os arquivos para publicar: o instalador e a versao portatil (zip).
# Uso: powershell -ExecutionPolicy Bypass -File release.ps1
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'

# 1. O programa
& (Join-Path $root 'build.ps1') | Out-Null
$dist = Join-Path $root 'dist'
$version = (Get-Item "$dist\Deckline.exe").VersionInfo.ProductVersion -replace '^(\d+\.\d+\.\d+).*$', '$1'

$out = Join-Path $root 'release'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory $out | Out-Null

# 2. O instalador, com o programa dentro dele
$setup = Join-Path $out "Deckline-$version-Setup.exe"
$src = Join-Path $root 'installer\Setup.cs'
$tmp = Join-Path $env:TEMP ("deckline-setup-" + [guid]::NewGuid().ToString('N') + '.cs')
(Get-Content $src -Raw -Encoding UTF8) -replace 'AssemblyVersion\("[^"]*"\)', "AssemblyVersion(`"$version.0`")" | Set-Content $tmp -Encoding UTF8
& "$fw\csc.exe" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ "/out:$setup" `
    "/win32icon:$root\src\app.ico" "/win32manifest:$root\installer\setup.manifest" `
    "/resource:$dist\Deckline.exe,Deckline.exe" "/resource:$dist\Deckline.exe.config,Deckline.exe.config" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll $tmp
$ok = $LASTEXITCODE -eq 0
Remove-Item $tmp -ErrorAction SilentlyContinue
if (-not $ok) { throw 'O instalador nao compilou.' }

# 3. A versao portatil: so copiar a pasta e abrir
$portable = Join-Path $out 'portatil'
New-Item -ItemType Directory $portable | Out-Null
Copy-Item "$dist\Deckline.exe", "$dist\Deckline.exe.config" $portable
@"
Deckline $version - versao portatil / portable version

PT: Descompacte esta pasta onde quiser e abra o Deckline.exe. As configuracoes
ficam no arquivo Deckline.ini, nesta mesma pasta. Para remover, desligue
"Abrir junto com o Windows" nas configuracoes e apague a pasta.

EN: Unzip this folder anywhere and open Deckline.exe. Settings are saved in
Deckline.ini, in this same folder. To remove it, turn off "Start with Windows"
in the settings and delete the folder.
"@ | Set-Content (Join-Path $portable 'LEIA-ME.txt') -Encoding UTF8
$zip = Join-Path $out "Deckline-$version-portatil.zip"
Compress-Archive -Path "$portable\*" -DestinationPath $zip
Remove-Item $portable -Recurse -Force

Get-ChildItem $out | ForEach-Object { '{0}  ({1:N0} KB)' -f $_.FullName, ($_.Length / 1KB) }

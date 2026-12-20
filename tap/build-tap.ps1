# Compila a pecinha DecklineTap.dll (C++) com as Ferramentas de Build do Visual Studio.
# So quem desenvolve precisa disso: quem usa o Deckline recebe a dll pronta.
param([string]$name)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vs = & $vswhere -products * -latest -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'Ferramentas de Build do Visual Studio (C++) nao encontradas.' }
$out = Join-Path (Split-Path $here) 'dist'
if (-not $name) { $name = "DecklineTap.dll" }
New-Item -ItemType Directory -Force $out | Out-Null
$cmd = "`"$vs\VC\Auxiliary\Build\vcvars64.bat`" >nul && cl /nologo /LD /EHsc /O2 /MT /W3 /std:c++17 /DUNICODE /D_UNICODE `"$here\DecklineTap.cpp`" /Fo`"$env:TEMP\\`" /Fe`"$out\$name`" /link /DEF:`"$here\DecklineTap.def`" ole32.lib oleaut32.lib user32.lib"
cmd /c $cmd
if ($LASTEXITCODE -ne 0) { throw 'A pecinha nao compilou.' }
Remove-Item "$out\DecklineTap.lib", "$out\DecklineTap.exp" -ErrorAction SilentlyContinue
"Pronto: $out\$name"

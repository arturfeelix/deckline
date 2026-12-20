# Compila o Deckline com o compilador que ja vem no Windows. Nao precisa instalar nada.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$src = Join-Path $root 'src'
$out = Join-Path $root 'dist'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
New-Item -ItemType Directory -Force $out | Out-Null

# Icone: desenhado aqui para nao depender de arquivo externo
$ico = Join-Path $src 'app.ico'
if (-not (Test-Path $ico)) {
    Add-Type -AssemblyName System.Drawing
    $images = foreach ($s in 16, 24, 32, 48, 256) {
        $bmp = New-Object System.Drawing.Bitmap $s, $s
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = 'AntiAlias'
        $u = $s / 16.0
        $bars = @(@(1.5, 9, '#4CC2FF'), @(6.5, 13, '#F1F3F5'), @(11.5, 6, '#6CCB7F'))
        $p = New-Object System.Drawing.Drawing2D.GraphicsPath
        $d = 7 * $u
        $p.AddArc(0, 0, $d, $d, 180, 90); $p.AddArc($s - $d - 0.5, 0, $d, $d, 270, 90)
        $p.AddArc($s - $d - 0.5, $s - $d - 0.5, $d, $d, 0, 90); $p.AddArc(0, $s - $d - 0.5, $d, $d, 90, 90); $p.CloseFigure()
        $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#1E2126'))), $p)
        foreach ($b in $bars) {
            $h = $b[1] * 0.75 * $u
            $g.FillRectangle((New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml($b[2]))), [single](($b[0] + 0.75) * $u), [single](13 * $u - $h), [single](2 * $u), [single]$h)
        }
        $g.Dispose()
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        , @($s, $ms.ToArray())
    }
    $fs = [System.IO.File]::Create($ico); $w = New-Object System.IO.BinaryWriter $fs
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$images.Count)
    $off = 6 + 16 * $images.Count
    foreach ($i in $images) {
        $w.Write([byte]($i[0] % 256)); $w.Write([byte]($i[0] % 256)); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
        $w.Write([uint32]$i[1].Length); $w.Write([uint32]$off); $off += $i[1].Length
    }
    foreach ($i in $images) { $w.Write([byte[]]$i[1]) }
    $w.Close()
}

$refs = 'PresentationFramework', 'PresentationCore', 'WindowsBase', 'UIAutomationClient', 'UIAutomationTypes' | ForEach-Object { "/r:$fw\WPF\$_.dll" }
$refs += 'System.Xaml', 'System', 'System.Core', 'System.Management', 'System.Web.Extensions', 'System.IO.Compression', 'System.IO.Compression.FileSystem' | ForEach-Object { "/r:$fw\$_.dll" }
$files = Get-ChildItem $src -Filter *.cs | ForEach-Object FullName

# A pecinha da bandeja vai dentro do exe: assim nenhuma copia (portatil, atualizada) fica sem ela.
# Ela e compilada a parte (tap\build-tap.ps1, precisa do Visual Studio); sem ela o Deckline so nao esconde icones.
$tapName = [regex]::Match((Get-Content (Join-Path $src 'TrayHider.cs') -Raw), 'DllImport\("(DecklineTap\d*\.dll)"\)').Groups[1].Value
$tap = Join-Path $out $tapName
$res = @("/resource:$src\Theme.xaml,Theme.xaml")
if ($tapName -and (Test-Path $tap)) { $res += "/resource:$tap,$tapName" } else { Write-Warning "Sem $tapName em dist: o Deckline vai sair sem a pecinha da bandeja." }

& "$fw\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /warn:3 "/out:$out\Deckline.exe" `
    "/win32manifest:$src\app.manifest" "/win32icon:$ico" $res $refs $files
if ($LASTEXITCODE -ne 0) { throw 'A compilacao falhou.' }

@'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8"/></startup>
  <runtime><gcConcurrent enabled="false"/></runtime>
</configuration>
'@ | Out-File "$out\Deckline.exe.config" -Encoding utf8
"Pronto: $out\Deckline.exe"

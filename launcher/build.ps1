# Compila o FB27 Launcher unificado (.NET Framework 4.8, WPF). Uso: pwsh -NoProfile -File build.ps1 [-Teste chave-de-teste.pem]
# Sem -Teste: chave pública OFICIAL -> dist\FB27Launcher.exe. Com -Teste: obj\FB27Launcher-teste.exe. Nunca aponte para chave PRIVADA.
param([string]$Teste)
$ErrorActionPreference = "Stop"
if (Get-Process fifa14 -ErrorAction SilentlyContinue) { throw "FIFA 14 aberto: nao compilo (regra do projeto)." }
(Get-Process -Id $PID).PriorityClass = "BelowNormal"
$pem = Get-Content -Raw ($Teste ? $Teste : (Join-Path $PSScriptRoot "..\fb27-assinatura-PUBLICA.pem"))
if ($pem -match "PRIVATE") { throw "Isso e uma chave PRIVADA. Use so a PUBLICA." }
$der = [Convert]::FromBase64String((($pem -split "`n" | Where-Object { $_ -notmatch "-----" -and $_.Trim() }) -join "").Trim())
if ($der.Length -ne 44) { throw "chave publica Ed25519 inesperada" }
$obj = Join-Path $PSScriptRoot "obj"; $dist = Join-Path $PSScriptRoot "dist"; New-Item -ItemType Directory -Force $obj, $dist | Out-Null
$nome = $Teste ? "FB27Launcher-teste" : "FB27Launcher"; $saida = Join-Path ($Teste ? $obj : $dist) "$nome.exe"
$chave = Join-Path $obj "Chave-$nome.cs"
"namespace FB27Launcher { static class Chave { public static readonly byte[] Publica = { $(($der[12..43] | ForEach-Object { '0x{0:x2}' -f $_ }) -join ', ') }; } }" | Set-Content -Encoding utf8 $chave
$rec = Join-Path $PSScriptRoot "recursos"; $gres = Join-Path $obj "$nome.g.resources"
$w = [System.Resources.ResourceWriter]::new($gres)
foreach ($f in "fundo.jpg","vidro.png","logo.png","fb27.ico","hn-cond-bold.ttf","hn-medium.ttf","ea-heavy.ttf") { $w.AddResource($f, [IO.MemoryStream]::new([IO.File]::ReadAllBytes((Join-Path $rec $f))), $true) }
$w.Close()
$csc = "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe"; $ref = "C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
$a = @("/noconfig","/nostdlib+","/nologo","/optimize+","/deterministic+","/platform:anycpu","/langversion:7.3","/codepage:65001","/nowarn:0649,1701", "/out:$saida",
  "/win32manifest:$PSScriptRoot\src\app.manifest", "/win32icon:$rec\fb27.ico", "/resource:$gres,$nome.g.resources", "/resource:$PSScriptRoot\..\CREDITOS.md,CREDITOS.md") +
  ("estilos.xaml","textos.tsv","novidades.json" | ForEach-Object { "/resource:$rec\$_,$_" }) + (Get-ChildItem "$PSScriptRoot\embutido\*.gz" | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }) +
  ("mscorlib","System","System.Core","System.Drawing","System.Windows.Forms","System.Numerics","System.Web.Extensions","System.IO.Compression","System.IO.Compression.FileSystem","System.Xaml","System.Xml","WindowsBase","PresentationCore","PresentationFramework","UIAutomationProvider","UIAutomationTypes" | ForEach-Object { "/r:$ref\$_.dll" }) +
  ($Teste ? @("/target:exe","/define:TESTE") : @("/target:winexe")) + (Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object FullName) + $chave
$rsp = Join-Path $obj "$nome.rsp"; $a | Where-Object { $_ -ne "/noconfig" } | ForEach-Object { '"' + $_ + '"' } | Set-Content -Encoding utf8 $rsp
& $csc /noconfig "@$rsp"; if ($LASTEXITCODE) { throw "csc falhou" }
Get-FileHash $saida | Format-List Hash, Path

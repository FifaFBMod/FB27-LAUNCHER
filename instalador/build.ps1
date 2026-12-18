# Compila o FB27 Instalador (.NET Framework 4.8, WinForms) com o csc do Visual Studio.
# Uso: powershell -NoProfile -File build.ps1 [-Chave caminho\PUBLICA.pem] [-Saida dist]
# Padrão: chave pública OFICIAL. Nunca aponte para uma chave PRIVADA.
# Reaproveita do launcher: src\Ed25519.cs (verificação da assinatura).
param(
  [string]$Chave = (Join-Path $PSScriptRoot "..\fb27-assinatura-PUBLICA.pem"),
  [string]$Saida = (Join-Path $PSScriptRoot "dist")
)
$ErrorActionPreference = "Stop"
if (Get-Process fifa14 -ErrorAction SilentlyContinue) { Write-Error "FIFA 14 aberto: nao compilo (regra do projeto)." }

$pem = Get-Content -Raw $Chave
if ($pem -match "PRIVATE") { Write-Error "Isso e uma chave PRIVADA. Use so a PUBLICA." }
$b64 = ($pem -split "`n" | Where-Object { $_ -notmatch "-----" -and $_.Trim() }) -join ""
$der = [Convert]::FromBase64String($b64.Trim())
if ($der.Length -ne 44) { Write-Error "chave publica Ed25519 inesperada ($($der.Length) bytes)" }
$bytes = ($der[12..43] | ForEach-Object { "0x{0:x2}" -f $_ }) -join ", "
$gerado = Join-Path $PSScriptRoot "obj"
New-Item -ItemType Directory -Force $gerado, $Saida | Out-Null
@"
// GERADO pelo build.ps1 a partir de $([IO.Path]::GetFileName($Chave)). Nao editar.
namespace FB27Launcher { static class Chave { public static readonly byte[] Publica = { $bytes }; } }
"@ | Set-Content -Encoding UTF8 (Join-Path $gerado "Chave.cs")

$csc = "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
$ref = "C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
$refs = "mscorlib","System","System.Core","System.Drawing","System.Windows.Forms","System.Numerics","System.Web.Extensions" |
  ForEach-Object { "/r:$ref\$_.dll" }
$src = @(Get-ChildItem (Join-Path $PSScriptRoot "src\*.cs") | ForEach-Object FullName) +
       (Join-Path $PSScriptRoot "..\launcher\src\Ed25519.cs") + (Join-Path $gerado "Chave.cs")
$comum = @("/noconfig","/nostdlib+","/nologo","/optimize+","/deterministic+","/platform:anycpu","/langversion:7.3","/codepage:65001","/nowarn:0649,1701") + $refs

function Compilar($alvo, $exe, $extra) {
  $args_ = $comum + @("/target:$alvo", "/out:$exe") + $extra + $src
  $p = Start-Process -FilePath $csc -ArgumentList ($args_ | ForEach-Object { '"' + $_ + '"' }) -NoNewWindow -Wait -PassThru -RedirectStandardOutput (Join-Path $gerado "csc.txt")
  Get-Content (Join-Path $gerado "csc.txt")
  if ($p.ExitCode -ne 0) { Write-Error "csc falhou: $exe" }
}
(Get-Process -Id $PID).PriorityClass = "BelowNormal"
$man = "/win32manifest:$(Join-Path $PSScriptRoot 'src\app.manifest')"
Compilar "winexe" (Join-Path $Saida "FB27-Instalador.exe") @($man)
Compilar "exe" (Join-Path $gerado "FB27-Instalador-teste.exe") @("/define:TESTE", $man)
Get-FileHash (Join-Path $Saida "FB27-Instalador.exe") | Format-List Hash, Path

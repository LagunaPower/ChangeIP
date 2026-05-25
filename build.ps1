$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$outDir = Join-Path $root "dist"
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"
}

if (-not (Test-Path $csc)) {
    throw "Compilateur C# .NET Framework introuvable."
}

New-Item -ItemType Directory -Force -Path $outDir | Out-Null

& $csc `
    /nologo `
    /target:winexe `
    /platform:anycpu `
    /out:"$outDir\ChangeIP.exe" `
    /win32icon:"$root\assets\ChangeIP.ico" `
    /win32manifest:"$root\app.manifest" `
    /resource:"$root\assets\ChangeIP.ico",ChangeIP.ico `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Drawing.dll `
    /reference:System.Management.dll `
    /reference:System.Windows.Forms.dll `
    /reference:System.Web.Extensions.dll `
    "$root\ChangeIP.cs"

if ($LASTEXITCODE -ne 0) {
    throw "La compilation a echoue avec le code $LASTEXITCODE."
}

Write-Host "Executable cree: $outDir\ChangeIP.exe"

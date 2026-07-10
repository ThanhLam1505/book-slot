$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$publishDir = Join-Path $root "publish"
$sdkVersion = "9.0.304"
$runtimeVersion = "8.0.19"

$csc = "C:\Program Files\dotnet\sdk\$sdkVersion\Roslyn\bincore\csc.dll"
$netRef = "C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref\$runtimeVersion\ref\net8.0"
$desktopRef = "C:\Program Files\dotnet\packs\Microsoft.WindowsDesktop.App.Ref\$runtimeVersion\ref\net8.0"

New-Item -ItemType Directory -Force -Path $publishDir | Out-Null

$refs = @()
$refs += Get-ChildItem -LiteralPath $netRef -Filter *.dll | ForEach-Object { "/reference:$($_.FullName)" }
$refs += Get-ChildItem -LiteralPath $desktopRef -Filter *.dll | ForEach-Object { "/reference:$($_.FullName)" }
$outFile = Join-Path $publishDir "BookSlotManager.exe"
$appDllFile = Join-Path $publishDir "BookSlotManager.dll"
$runtimeConfigFile = Join-Path $publishDir "BookSlotManager.runtimeconfig.json"
$sourceAppHost = "C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Host.win-x64\$runtimeVersion\runtimes\win-x64\native\apphost.exe"

& dotnet $csc `
    /noconfig `
    /nostdlib+ `
    /target:winexe `
    /langversion:latest `
    /nullable:enable `
    "/out:$appDllFile" `
    (Join-Path $root "Program.cs") `
    (Join-Path $root "Form1.cs") `
    (Join-Path $root "Form1.Designer.cs") `
    @refs

if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

@'
{
  "runtimeOptions": {
    "tfm": "net8.0",
    "frameworks": [
      {
        "name": "Microsoft.NETCore.App",
        "version": "8.0.0"
      },
      {
        "name": "Microsoft.WindowsDesktop.App",
        "version": "8.0.0"
      }
    ]
  }
}
'@ | Set-Content -LiteralPath $runtimeConfigFile -Encoding UTF8

Copy-Item -LiteralPath $sourceAppHost -Destination $outFile -Force

$bytes = [System.IO.File]::ReadAllBytes($outFile)
$placeholder = [System.Text.Encoding]::UTF8.GetBytes("c3ab8ff13720e8ad9047dd39466b3c8974e592c2fa383d4a3960714caef0c4f2")
$appName = [System.Text.Encoding]::UTF8.GetBytes("BookSlotManager.dll")
$offset = -1

for ($i = 0; $i -le $bytes.Length - $placeholder.Length; $i++) {
    $matched = $true
    for ($j = 0; $j -lt $placeholder.Length; $j++) {
        if ($bytes[$i + $j] -ne $placeholder[$j]) {
            $matched = $false
            break
        }
    }

    if ($matched) {
        $offset = $i
        break
    }
}

if ($offset -lt 0) {
    throw "Could not find the apphost placeholder."
}

for ($j = 0; $j -lt $placeholder.Length; $j++) {
    $bytes[$offset + $j] = 0
}

for ($j = 0; $j -lt $appName.Length; $j++) {
    $bytes[$offset + $j] = $appName[$j]
}

$peHeaderOffset = [BitConverter]::ToInt32($bytes, 0x3C)
$optionalHeaderOffset = $peHeaderOffset + 24
$subsystemOffset = $optionalHeaderOffset + 68
$bytes[$subsystemOffset] = 2
$bytes[$subsystemOffset + 1] = 0

[System.IO.File]::WriteAllBytes($outFile, $bytes)

Write-Host "Created: $outFile"

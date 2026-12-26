param(
    [string]$Output = (Join-Path $PSScriptRoot 'preview\v0.4.0-preview.1'),
    [string]$OfflineAudioPath = ''
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $arguments = @('publish', 'EriMixer.csproj', '-c', 'Release', '-p:RoutingPreview=true', '--self-contained', 'false', '-o', $Output)
    if ($OfflineAudioPath) {
        $OfflineAudioPath = (Resolve-Path -LiteralPath $OfflineAudioPath).Path
        foreach ($dll in @('NAudio.Core.dll', 'NAudio.Wasapi.dll')) {
            if (-not (Test-Path -LiteralPath (Join-Path $OfflineAudioPath $dll))) { throw "Missing $dll" }
        }
        $arguments += "-p:OfflineAudioPath=$OfflineAudioPath"
    }
    & dotnet @arguments
    if ($LASTEXITCODE -ne 0) { throw 'Preview build failed. Close any running preview before rebuilding its folder.' }
    Write-Output (Join-Path ([IO.Path]::GetFullPath($Output)) 'EriMixer.Preview.exe')
}
finally { Pop-Location }

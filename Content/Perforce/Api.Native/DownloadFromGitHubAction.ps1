param(
    [string]$Workflow = "build-Content_Perforce_Api.Native.yml",
    [string]$Branch = "main"
)

$ErrorActionPreference = "Stop"

$stampFile = "artifacts/.native-fetch-run-id"
$runId = gh run list `
    --workflow $Workflow `
    --branch $Branch `
    --status success `
    --limit 1 `
    --json databaseId `
    --jq ".[0].databaseId"

if (-not $runId) {
    throw "No successful run found for '$Workflow' on branch '$Branch'."
}

$targets = @(
    @{
        Name = "Content_Perforce_Api.Native-MacOS"
        Dir  = "artifacts/MacOS/Release"
        File = "WW.VV.Content.Perforce.Api.Native.dylib"
    },
    @{
        Name = "Content_Perforce_Api.Native-Linux"
        Dir  = "artifacts/Linux/Release"
        File = "WW.VV.Content.Perforce.Api.Native.so"
    }
)

$allFilesExist = ($targets | Where-Object {
    -not (Test-Path (Join-Path $_.Dir $_.File))
}).Count -eq 0

if ((Test-Path $stampFile) -and $allFilesExist) {
    $cachedRunId = (Get-Content $stampFile -Raw).Trim()
    if ($cachedRunId -eq $runId) {
        Write-Host "Native artifacts already up to date (run $runId). Skipping download."
        return
    }
}

if (Test-Path $stampFile) {
    Remove-Item $stampFile -Force
}

foreach ($target in $targets) {
    New-Item -ItemType Directory -Force -Path $target.Dir | Out-Null
    Remove-Item (Join-Path $target.Dir $target.File) -Force 

    gh run download $runId --name $target.Name --dir $target.Dir
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to download '$($target.Name)' from run $runId."
    }
    Write-Host "Downloaded $($target.Name) from run $runId -> $($target.Dir)"
}

Set-Content -Path $stampFile -Value $runId -NoNewline

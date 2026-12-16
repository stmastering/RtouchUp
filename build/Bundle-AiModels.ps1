param(
    [Parameter(Mandatory=$true)][string]$Destination
)
$ErrorActionPreference = "Stop"
$models = @(
    @{
        Name = "face-parsing-bisenet.onnx"
        Url = "https://github.com/clibdev/face-parsing.PyTorch/releases/download/1.0.0/face-parsing-bisenet.onnx"
        Size = 53203592
        Sha256 = "37cc52ffdf0ccb45a555a4a1a52d59266959da5cee981c244177d9768447ff37"
    },
    @{
        Name = "ultraface-rfb-320.onnx"
        Url = "https://github.com/clibdev/Ultra-Light-Fast-Generic-Face-Detector-1MB/releases/download/1.0.0/ultraface-rfb-320.onnx"
        Size = 1231012
        Sha256 = "8611231d4e6c1f3cda9eb5365518ab1c230df71090c11ed8e701b6ab9b7c58bd"
    }
)
New-Item -ItemType Directory -Force -Path $Destination | Out-Null
foreach ($model in $models) {
    $target = Join-Path $Destination $model.Name
    if (Test-Path $target) {
        $existing = Get-FileHash -Algorithm SHA256 -Path $target
        if ($existing.Hash.ToLowerInvariant() -eq $model.Sha256) { continue }
        Remove-Item -Force $target
    }
    $temporary = "$target.download"
    try {
        Invoke-WebRequest -Uri $model.Url -OutFile $temporary
        $file = Get-Item $temporary
        if ($file.Length -ne $model.Size) { throw "Unexpected size for $($model.Name): $($file.Length)" }
        $hash = (Get-FileHash -Algorithm SHA256 -Path $temporary).Hash.ToLowerInvariant()
        if ($hash -ne $model.Sha256) { throw "SHA-256 verification failed for $($model.Name)" }
        Move-Item -Force $temporary $target
        Write-Host "Bundled and verified $($model.Name)"
    }
    finally {
        if (Test-Path $temporary) { Remove-Item -Force $temporary }
    }
}

# DAMO ABPN learned skin retouching and local blemish networks.
& (Join-Path $PSScriptRoot "Prepare-AbpnModels.ps1") -Destination $Destination
if ($LASTEXITCODE -ne 0) { throw "DAMO ABPN model preparation failed." }

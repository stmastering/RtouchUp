param(
    [Parameter(Mandatory=$true)][string]$Destination
)
$ErrorActionPreference = "Stop"
$revision = "fd8e7ea8ec9fc36ee37f7153754e5f9848d21a59"
$base = "https://huggingface.co/camenduru/facechain-colab/resolve/$revision/hub/damo/cv_unet_skin_retouching_torch"
$assets = @(
    @{ Name = "pytorch_model.pt"; Size = 56_200_000; Sha256 = "760d0c0b95c4e0a692165677fe2b82dbdf8fbbd4a3780ca966599c627b082993" },
    @{ Name = "joint_20210926.pth"; Size = 239_000_000; Sha256 = "c9e1388b19d9334c90db08308c86de208f535920ee381ae8a9cb63484a78351a" }
)
New-Item -ItemType Directory -Force -Path $Destination | Out-Null
foreach ($asset in $assets) {
    $target = Join-Path $Destination $asset.Name
    if (Test-Path $target) {
        $existing = (Get-FileHash -Algorithm SHA256 $target).Hash.ToLowerInvariant()
        if ($existing -eq $asset.Sha256) { continue }
        Remove-Item -Force $target
    }
    $temporary = "$target.download"
    try {
        Invoke-WebRequest -Uri "$base/$($asset.Name)" -OutFile $temporary
        $hash = (Get-FileHash -Algorithm SHA256 $temporary).Hash.ToLowerInvariant()
        if ($hash -ne $asset.Sha256) { throw "SHA-256 mismatch for $($asset.Name): $hash" }
        Move-Item -Force $temporary $target
        Write-Host "Downloaded and verified DAMO $($asset.Name)"
    }
    finally {
        if (Test-Path $temporary) { Remove-Item -Force $temporary }
    }
}
$python = Get-Command python -ErrorAction SilentlyContinue
if (-not $python) { throw "Python 3 with torch and onnx is required to export DAMO weights." }
$exporter = Join-Path $PSScriptRoot "..\tools\abpn\export_skin_retouching_onnx.py"
& $python.Source $exporter --model-dir $Destination --skip-face
if ($LASTEXITCODE -ne 0) { throw "DAMO ONNX export failed with exit code $LASTEXITCODE." }
foreach ($name in @("retouch_generator.onnx", "local_detection.onnx", "local_inpainting.onnx")) {
    $path = Join-Path $Destination $name
    if (!(Test-Path $path) -or (Get-Item $path).Length -lt 1MB) { throw "Missing or invalid exported model: $name" }
}

param([switch]$AI,[switch]$CoreOnly,[string]$Cache = "$PSScriptRoot\bin\cache")
$ErrorActionPreference = 'Stop'
$bin = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force -Path $bin,$Cache | Out-Null

function Get-VerifiedPack([string]$Name,[string]$Uri,[string]$Hash) {
    $file = Join-Path $Cache $Name
    if (!(Test-Path -LiteralPath $file) -or (Get-FileHash -LiteralPath $file).Hash -ne $Hash) {
        Write-Host "Downloading $Name"
        curl.exe --proto '=https' --proto-redir '=https' --fail --location --retry 3 --output "$file.part" $Uri
        if ($LASTEXITCODE -ne 0 -or (Get-FileHash -LiteralPath "$file.part").Hash -ne $Hash) {
            throw "Download or digest verification failed for $Name"
        }
        Move-Item -LiteralPath "$file.part" -Destination $file -Force
    }
    if ($Name.EndsWith('.zip')) {
        $dir = Join-Path $Cache ([IO.Path]::GetFileNameWithoutExtension($Name))
        Expand-Archive -LiteralPath $file -DestinationPath $dir -Force
    }
}

Get-VerifiedPack 'naudio.zip' 'https://api.nuget.org/v3-flatcontainer/naudio/1.10.0/naudio.1.10.0.nupkg' 'E4A80EED41DAD794695F9C114432DE4667D20BDFA80825AA94D159708CF29217'
Copy-Item "$Cache\naudio\lib\net35\NAudio.dll" $bin -Force
if (!$CoreOnly) {
    Get-VerifiedPack 'hi.zip' 'https://alphacephei.com/vosk/models/vosk-model-small-hi-0.22.zip' '7C50A10866889F0AC21D912C20537A055A597ED09FC1D3E5BCD798F9F0017E48'
    Get-VerifiedPack 'rn.zip' 'https://files.pythonhosted.org/packages/e3/a0/d15da42873e1a8474c9147de59845345ba91e495e6a2f505dfd30d39cfde/pyrnnoise-0.4.6-py3-none-win_amd64.whl' 'f34c07815581e110a84e820e7abf452578ad6d2d8af4b4178e2541d247e2d634'
    Get-VerifiedPack 'sherpa.zip' 'https://api.nuget.org/v3-flatcontainer/org.k2fsa.sherpa.onnx.runtime.win-x64/1.12.20/org.k2fsa.sherpa.onnx.runtime.win-x64.1.12.20.nupkg' 'BAEFF582991D3A0DF16B39634563E39F1FACD307C5ED9106087ED79B8CEA4B3C'
    Get-VerifiedPack 'silero.onnx' 'https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/silero_vad.onnx' '9E2449E1087496D8D4CABA907F23E0BD3F78D91FA552479BB9C23AC09CBB1FD6'
    New-Item -ItemType Directory -Force "$bin\hindi" | Out-Null
    Copy-Item "$Cache\hi\vosk-model-small-hi-0.22\*" "$bin\hindi" -Recurse -Force
    Copy-Item "$Cache\sherpa\runtimes\win-x64\native\*.dll","$Cache\silero.onnx","$Cache\rn\pyrnnoise-0.4.6.data\purelib\pyrnnoise\rnnoise.dll" $bin -Force
    Get-VerifiedPack 'vosk.zip' 'https://files.pythonhosted.org/packages/c0/4c/deb0861f7da9696f8a255f1731bb73e9412cca29c4b3888a3fcb2a930a59/vosk-0.3.45-py3-none-win_amd64.whl' '6994ddc68556c7e5730c3b6f6bad13320e3519b13ce3ed2aa25a86724e7c10ac'
    Get-VerifiedPack 'voice.zip' 'https://alphacephei.com/vosk/models/vosk-model-small-en-us-0.15.zip' '30F26242C4EB449F948E42CB302DD7A686CB29A3423A8367F99FF41780942498'
    Copy-Item "$Cache\vosk\vosk\*.dll" $bin -Force
    New-Item -ItemType Directory -Force "$bin\voice" | Out-Null
    Copy-Item "$Cache\voice\vosk-model-small-en-us-0.15\*" "$bin\voice" -Recurse -Force
}
if ($AI) {
    Get-VerifiedPack 'turbo.bin' 'https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-large-v3-turbo-q5_0.bin' '394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2'
    Get-VerifiedPack 'whisper.zip' 'https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-x64.zip' 'ecca07b277d943e9b9f4712856a144b857271a6b333104e511e1988e80db582b'
    Get-VerifiedPack 'base.bin' 'https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-base.bin' '60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe'
    New-Item -ItemType Directory -Force "$bin\whisper" | Out-Null
    Copy-Item "$Cache\turbo.bin" "$bin\whisper" -Force
    Copy-Item "$Cache\whisper\Release\*.dll","$Cache\whisper\Release\whisper-server.exe","$Cache\base.bin" "$bin\whisper" -Force
    Get-VerifiedPack 'llama.zip' 'https://github.com/ggml-org/llama.cpp/releases/download/b13569/llama-b13569-bin-win-cpu-x64.zip' '778bfaefae5324ce9f5d1e188a5ed58890de06c9bc136510b7829e8318aceccc'
    Get-VerifiedPack 'qwen.gguf' 'https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF/resolve/main/qwen2.5-0.5b-instruct-q4_k_m.gguf' '74a4da8c9fdbcd15bd1f6d01d621410d31c6fc00986f5eb687824e7b93d7a9db'
    New-Item -ItemType Directory -Force "$bin\ai" | Out-Null
    Get-VerifiedPack 'screen.gguf' 'https://huggingface.co/CompendiumLabs/bge-small-en-v1.5-gguf/resolve/d32f8c040ea3b516330eeb75b72bcc2d3a780ab7/bge-small-en-v1.5-q8_0.gguf' 'ec38e8da142596baa913124ae50550de284b6916bf59577ef2f0cb9660c2f514'
    Copy-Item "$Cache\screen.gguf" "$bin\ai" -Force
    Copy-Item "$Cache\llama\*.dll","$Cache\llama\llama-server.exe","$Cache\llama\LICENSE*","$Cache\qwen.gguf" "$bin\ai" -Force
}
& "$PSScriptRoot\build.cmd"
if ($LASTEXITCODE -ne 0) {throw 'Glide build failed.'}
Write-Host "Ready: $bin\Glide07.exe"

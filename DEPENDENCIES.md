# Third-party components

Glide source is MIT licensed. The source archive downloads external packages during setup. Their own licenses apply. The installed bin directory is local working material. Review all third-party notices and redistribution obligations before publishing a binary bundle.

| Component | Use | Project |
| --- | --- | --- |
| NAudio 1.10 | Microphone and test audio conversion | [NAudio](https://github.com/naudio/NAudio) |
| Vosk 0.3.45 and small English US model 0.15 | Offline speech recognition | [Vosk](https://alphacephei.com/vosk/models) |
| llama.cpp b13569 Windows x64 CPU build | Inference server | [Release](https://github.com/ggml-org/llama.cpp/releases/tag/b13569) |
| Qwen2.5 0.5B Instruct Q4_K_M | Optional local command classification | [Model](https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF) |

The installer pins SHA-256 digests in setup.ps1. Voice and AI assets are ignored by Git. Windows supplies .NET Framework, UI Automation, speech synthesis for testing and OCR. The optional Ollama path requires a separately installed local service and model.

The full installer checks and downloads [whisper.cpp b5907](https://github.com/ggml-org/whisper.cpp/releases/tag/b5907), [multilingual Base and Large v3 Turbo Q5](https://huggingface.co/ggerganov/whisper.cpp). Turbo adds about 574 MB plus installer cache. Optional Groq and Sarvam speech use separate third-party services. No API key ships with Glide.

## Screen guide

Full setup downloads the pinned [BGE small English v1.5 Q8 GGUF](https://huggingface.co/CompendiumLabs/bge-small-en-v1.5-gguf/tree/d32f8c040ea3b516330eeb75b72bcc2d3a780ab7) and checks its SHA-256 digest. It uses the existing local llama.cpp server for text embeddings. Windows OCR and UI Automation inspect the active window. The model receives the request and control labels. No screenshots are sent to it.

## 0.4 audio components

The offline audio pack adds [Vosk Hindi small 0.22](https://alphacephei.com/vosk/models), [sherpa-onnx 1.12.20](https://www.nuget.org/packages/org.k2fsa.sherpa.onnx.runtime.win-x64/1.12.20) with ONNX Runtime, [Silero VAD](https://github.com/snakers4/silero-vad), and the RNNoise Windows library from [pyrnnoise 0.4.6](https://pypi.org/project/pyrnnoise/0.4.6/). Python is not needed by the app. The setup script checks the downloaded packages before extracting files. A changed digest requires reviewing the new package and updating its pin.

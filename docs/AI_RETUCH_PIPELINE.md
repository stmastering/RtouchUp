# AI portrait retouch pipeline

## Product behaviour

The primary AI Retouch action is automatic and non-destructive. It starts from the original decoded pixels, processes every detected face independently, merges the face crops, and returns a preview. It must never run repeatedly on its previous output.

The manual brush remains a separate tool and writes to an editable mask. AI Retouch does not require the user to paint a mask.

## Recommended model stack

| Stage | Candidate | Footprint | Licence / status | Decision |
|---|---|---:|---|---|
| Face parsing | SegFormer-B0 from yakhyo/face-parsing | ~16 MB ONNX, 3.7M params | MIT code; verify exact weight terms and pin artifact hash before distribution | Preferred small face-part parser. Requires face crops; not a full-image detector. |
| Face parsing fallback | BiSeNet ResNet18 | ~53 MB ONNX | MIT repo; verify weight terms and hash | Existing compatibility candidate; larger than B0. |
| Skin smoothing | Alibaba DAMO ABPN / cv_unet_skin_retouching_torch | Model stages vary; ONNX exports exist in community adaptation | Upstream model card states Apache-2.0; preserve attribution and validate weights | Best task-specific learned smoother candidate. Benchmark quality and runtime before default enablement. |
| Blemish probability | DetectionUNet from ellyxeo/skin-retouch-gpu | 18M parameters; 768x768 | Apache-2.0, but published artifact is LiteRT/TFLite, not ONNX | Useful candidate only if adding LiteRT runtime or converting and validating a reproducible ONNX export. It does not inpaint by itself. |
| Skin blend layer | UNet from ellyxeo/skin-retouch-gpu | 13.4M parameters; 512x512 | Apache-2.0; published artifact LiteRT/TFLite | Promising learned smoothing layer; not a ready-made ONNX Runtime asset. |
| Face detection / landmarks | MediaPipe Face Landmarker | Small task model; exact model bundle varies | Apache-2.0 | Use for multi-face crops and stable under-eye / cheek / forehead regions. Pin exact model bundle and hash before shipping. |

Do not silently substitute model formats. The ellyxeo weights are .tflite.gz, and the blemish network returns a probability map only; the card explicitly leaves inpainting to another model. The project currently uses ONNX Runtime DirectML, so those files cannot be loaded by the current ONNX session without a separately validated conversion or a LiteRT runtime.

## Automatic AI Retouch stages

1. Face detection and landmarks — find all faces, estimate face rectangles and landmarks; skip tiny or low-confidence faces and report this in status.
2. Face parsing — run a compact parser on aligned/cropped faces. Build soft masks for skin, under-eye, forehead, cheeks, nose and chin. Exclude eyes, eyebrows, nostrils, lips, teeth, hair, glasses and background.
3. Blemish detection — use a dedicated probability map when an approved compatible model is available. Combine it with local contrast / colour outlier checks to reject freckles, moles, pores and intentional marks. Never remove all high-frequency detail.
4. Blemish removal — inpaint only small isolated defect regions using surrounding skin texture, then feather the blend. Large marks, edges and uncertain detections should be left untouched rather than hallucinated.
5. Skin smoothing — apply the learned blend layer or edge-aware multi-scale/bilateral-grid smoothing only inside the soft skin mask. Restore high-frequency texture from the original image after smoothing.
6. Redness and tone equalization — use conservative local Lab/HSV chroma correction, not global whitening. Estimate nearby skin tone from a ring around the affected region; limit hue/chroma changes and preserve luminance structure.
7. Under-eye correction — derive a soft region from face landmarks and parsing, estimate the local cheek reference tone, reduce excess chroma and broad low-frequency darkness with a low-opacity dodge / colour blend. Protect eyelids, eye contour and natural folds.
8. Blend and preview — composite all operations against the untouched original, preserve alpha and bit depth where supported, and expose Before/After plus undo.

## Safety and quality gates

- No face geometry edits, face replacement, or generative reconstruction in the default retouch button.
- Preserve pores and fine lines. Retouch strength must be bounded and default to a natural setting.
- Freckles, moles, birthmarks, beard stubble and makeup are not defects by default.
- Do not brighten the whole face to conceal under-eye circles; local tone matching only.
- Multi-face images must be processed independently with per-face masks.
- Keep original image immutable; Undo restores the original preview state.
- Add golden-image tests for different skin tones, lighting, makeup, facial hair, glasses, multiple faces, and high-resolution inputs before calling a model production-ready.

## Licensing and model distribution

The application is intended for non-commercial use, but this does not replace the licence attached to each model. Keep per-model source, author, licence text, checksum, preprocessing metadata, input/output tensor contract and attribution in the model catalogue. Do not redistribute an artifact until its exact weight licence and checksum have been verified. Downloads must use HTTPS and be checked before atomic installation.

## Current implementation gap

The repository currently has an ONNX Runtime DirectML dependency, a face-parsing session, a model downloader, and a conservative native masked smoother. The desktop AI install button only downloads the current parser. It does not yet execute the complete automatic retouch pipeline. The existing face parser also needs a validated face-crop/detection stage and preprocessing matched to its actual exported model contract before its mask is trusted.

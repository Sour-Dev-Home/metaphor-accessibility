# Open TTS models: licences, voices, hardware and upkeep, for the movie narration track (#2161)

- **Source:** read with WebFetch (a page-to-markdown tool; quotes are as the tool returned them) on 2026-12-18, and
  GitHub's REST API through `gh api repos/<owner>/<repo>` and `.../releases/latest` the same day. Pages:
  - Kokoro: `https://huggingface.co/hexgrad/Kokoro-82M`, `https://huggingface.co/hexgrad/Kokoro-82M/raw/main/VOICES.md`,
    `https://github.com/hexgrad/kokoro`
  - Piper voices: `https://huggingface.co/rhasspy/piper-voices/blob/main/en/en_GB/cori/high/MODEL_CARD`,
    `https://huggingface.co/rhasspy/piper-voices/blob/main/en/en_US/hfc_female/medium/MODEL_CARD`
  - XTTS-v2: `https://huggingface.co/coqui/XTTS-v2`, `https://huggingface.co/coqui/XTTS-v2/raw/main/LICENSE.txt`
    (`https://coqui.ai/cpml` returned HTTP 404)
  - F5-TTS: `https://huggingface.co/SWivid/F5-TTS`
  - StyleTTS 2: `https://github.com/yl4579/StyleTTS2`
  - Orpheus: `https://huggingface.co/canopylabs/orpheus-3b-0.1-ft`
  - Chatterbox: `https://github.com/resemble-ai/chatterbox`
  - Sesame CSM: `https://huggingface.co/sesame/csm-1b`
  - Dia: `https://huggingface.co/nari-labs/Dia-1.6B`
  - Voxtral TTS: `https://huggingface.co/mistralai/Voxtral-4B-TTS-2603`
  - Phonon: `https://gradium.ai/blog/release-phonon-open-weight`, `https://huggingface.co/gradium/phonon-31m-en`,
    `https://huggingface.co/gradium/phonon-voices`
  - Pocket TTS: `https://huggingface.co/kyutai/pocket-tts`

  Nothing was downloaded, installed or run. Earlier reads of Kokoro and Piper are
  [kokoro-licence-2026-11-24.md](kokoro-licence-2026-11-24.md) and [piper-licence-2026-11-24.md](piper-licence-2026-11-24.md).
- **Saved:** 2026-12-18.
- **Game build:** none (third-party models; nothing here depends on a Metaphor: ReFantazio build).

## Repository upkeep (GitHub API, 2026-12-18)

| Repository | Archived | Last push | Licence (GitHub's detection) | Latest release |
|---|---|---|---|---|
| hexgrad/kokoro | no | 2025-08-06 | Apache-2.0 | none |
| OHF-Voice/piper1-gpl | no | 2026-12-18 | GPL-3.0 | v1.9.2, 2026-12-15 |
| coqui-ai/TTS | no | 2024-08-16 | MPL-2.0 | v0.22.0, 2023-12-12 |
| idiap/coqui-ai-TTS (the maintained fork) | no | 2026-12-17 | MPL-2.0 | v0.29.0, 2026-12-17 |
| SWivid/F5-TTS | no | 2026-12-18 | MIT | 1.2.0, 2026-11-26 |
| yl4579/StyleTTS2 | no | 2024-08-10 | MIT | none |
| canopyai/Orpheus-TTS | no | 2025-12-05 | Apache-2.0 | none |
| resemble-ai/chatterbox | no | 2026-11-04 | MIT | v0.1.2, 2025-06-13 |
| SesameAILabs/csm | no | 2025-05-27 | Apache-2.0 | none |
| nari-labs/dia | no | 2025-11-19 | Apache-2.0 | none |
| rany2/edge-tts | no | 2026-12-17 | NOASSERTION | 7.4.2, 2026-11-30 |

## Kokoro-82M

- "This is an Apache-licensed model." Trained "exclusively on permissive/non-copyrighted audio data and IPA phoneme
  labels"; "No synthetic audio from open TTS models or 'custom voice clones'". The tool's summary adds that synthetic
  audio from closed TTS models by large providers was used in training [NEEDS VERIFICATION: wording not quoted].
- Latest v1.0, 2025 Jan 27; 8 languages, 54 voices. The card prices hosted use "under $1 per million characters".
- `VOICES.md`: no licence statement for any English voice; licence entries appear only in the Japanese and French tables.
  English grades: `af_heart` A, `af_bella` A-, `af_nicole` B-, `bf_emma` B-; most others C or D; `am_adam` F+.
- GitHub README: `speed` argument on the pipeline; custom pronunciation by markdown link, "[Kokoro](/kˈOkəɹO/)"; lang
  codes a (US English), b (UK English), e, f, h, i, j, p, z. espeak-ng is needed for English out-of-vocabulary fallback.
  No CPU, ONNX or maintenance statement; 191 open issues, 47 open PRs.

## Piper voices

- `en_GB/cori/high`: "URL: https://librivox.org", "All recordings came from LibriVox.org", "License: public domain";
  "Trained from scratch on high quality settings for 500 epochs"; about 24 hours of recordings.
- `en_US/hfc_female/medium`: dataset URL `https://ast-astrec.nict.go.jp/en/release/hi-fi-captain/`, licence
  CC BY-NC-SA 4.0; "Finetuned from the U.S. English hifi_tts_92 base model".

## XTTS-v2 (Coqui)

- Card: "This model is licensed under Coqui Public Model License"; 17 languages; "Voice cloning with just a 6-second
  audio clip".
- `LICENSE.txt`: "Coqui Public Model License 1.0.0". Non-commercial purposes are limited to cases where "you do not
  receive any direct or indirect payment arising from the use of the model or its output"; "Use for revenue-generating
  activity" is not one. The non-commercial limit names "the model or its output". "These terms do not imply any other
  licenses." No route to a commercial licence is described.

## F5-TTS

- Card metadata: "License: cc-by-nc-4.0"; trained on "amphion/Emilia-Dataset". Code licence on GitHub: MIT (API).
  Languages and whether a reference prompt is required: not stated on the card.

## StyleTTS 2

- "Code: MIT License". Pre-trained models: "you agree to inform the listeners that the speech samples are synthesized by
  the pre-trained models" and "you agree to only use voices whose speakers grant the permission to have their voice
  cloned"; per its Common Issues these apply when "the voices are **NOT** in the training set". Pre-trained on LJSpeech
  and LibriTTS; PL-BERT "pre-trained on English (Wikipedia) corpus only".

## Orpheus 3B

- Card: "License: apache-2.0"; built on `meta-llama/Llama-3.2-3B-Instruct`; English only; released March 18, 2025;
  "Control speech and emotion characteristics with simple tags"; gated repository. The card does not discuss the base
  model's own licence [NEEDS VERIFICATION: whether the Llama 3.2 Community License binds this fine-tune].

## Chatterbox (Resemble AI)

- "As of August 2026, Chatterbox is retired research and is no longer maintained." "The code stays public as an
  archive under the MIT license, with no support, updates, or paid tier."
- Variants: Turbo 350M (English), Nano 110M (English, "3x faster than realtime on 8 CPU cores"), Multilingual V3 500M
  (23 languages), original 500M (English, `exaggeration` and `cfg_weight`).
- "Every audio file generated by Chatterbox includes Resemble AI's Perth (Perceptual Threshold) Watermarker."
- Turbo "requires a reference clip for voice cloning"; the original has a default voice.

## Sesame CSM-1B

- "License: apache-2.0"; "a Llama backbone and a smaller audio decoder that produces Mimi audio codes"; English, with
  "some capacity for non-English languages"; "has not been fine-tuned on any specific voice"; "CSM sounds best when
  provided with context"; "Do not use this model to generate speech that mimics real individuals without their
  explicit consent." Released 2025/03/13.

## Dia-1.6B (Nari Labs)

- "This project is licensed under the Apache License 2.0"; "The model only supports English generation at the moment";
  "you will get different voices every time you run the model", fixed by an audio prompt "or fixing the seed";
  "requires around 10GB of VRAM"; "tested on only GPUs (pytorch 2.0+, CUDA 12.6). CPU support is to be added soon."
  "Do not produce audio resembling real individuals without permission."

## Voxtral TTS (Mistral)

- "The provided voice-references compatible with this model are licensed under CC BY-NC 4." "Thus, this model inherits
  the same license." 20 preset voices; nine languages; "can run on a single GPU with >= 16GB memory". Paper dated
  Mar 26 (2026).

## Phonon (Gradium)

- Blog (released October 20, 2026): Phonon 31m "Apache 2.0", English only, 37 voices; Phonon 40m and 40m multilingual
  "CC BY-NC". "Phonon 31m starts speaking in just 7 ms on a laptop CPU" (MacBook Air M5); Raspberry Pi 5 "3.7 times
  faster than real time". Training data not named.
- `phonon-31m-en` card: "The weights, tokenizer and voices in this repository are released under Apache 2.0"; runtime
  "MIT OR Apache-2.0"; "Phonon builds on Pocket TTS and the Mimi codec, developed by Kyutai"; `model.q8.gguf` 64.5 MB;
  `pip install ptts`. "Do not use Phonon to impersonate a real person", "to clone a voice without the speaker's
  consent"; "Tell listeners when speech is synthetic where that matters to them." Speed control and phoneme or lexicon
  input: not mentioned.
- `phonon-voices`: "License: apache-2.0"; "153 Gradium catalogue voices in 17 locales, plus 12 English character
  voices"; character voices "made with Gradium Voice Design". How the catalogue voices were made: not stated.

## Pocket TTS (Kyutai)

- "License: cc-by-4.0" (weights); 100M parameters; English, French, German, Portuguese, Italian, Spanish; "~6x
  real-time on a CPU of MacBook Air M4", "Uses only 2 CPU cores". 26 preset voices whose files come from folders named
  vctk, expresso, ears, voice-zero, voice-donations and unmute-prod-website; per-voice licences are on a separate page
  (not read). Prohibited: "voice impersonation or cloning without explicit and lawful consent".

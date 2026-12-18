# Cloud TTS: prices, output terms and disclosure rules, for the movie narration track (#2161)

- **Source:** read with WebFetch (a page-to-markdown tool; quotes are as the tool returned them) on 2026-12-18:
  - Azure: `https://azure.microsoft.com/en-us/pricing/details/cognitive-services/speech-services/` (prices shown as
    "$-" placeholders), so prices were read from Azure's retail prices API,
    `https://prices.azure.com/api/retail/prices?$filter=armRegionName eq 'eastus' and productName eq 'Azure Speech' and contains(meterName, 'Neural')`;
    `https://learn.microsoft.com/en-us/azure/ai-foundry/responsible-ai/speech-service/text-to-speech/transparency-note`
    (page `updated_at` 2026-12-16)
  - Edge's online voices through a third-party client: `https://github.com/rany2/edge-tts`
  - ElevenLabs: `https://elevenlabs.io/pricing`, `https://elevenlabs.io/terms-of-use`
  - OpenAI: `https://developers.openai.com/api/docs/pricing`, `https://developers.openai.com/api/docs/guides/text-to-speech`
  - Google: `https://cloud.google.com/text-to-speech/pricing`
  Nothing was bought, signed up for or called.
- **Saved:** 2026-12-18.
- **Game build:** none (third-party services).

## Microsoft Azure Speech (US East, USD, retail API)

| SKU | Meter | Unit | Price | Effective |
|---|---|---|---|---|
| S1 | S1 Neural Text To Speech Characters | 1M | 15.00 | 2024-02-01 |
| Neural HD Text to Speech | Neural HD Text to Speech Characters | 1M | 22.00 | 2026-03-01 |
| S1 | S1 Neural Long Audio Characters | 1M | 100.00 | 2021-02-01 |
| S1 | S1 Custom Neural Realtime Characters | 1M | 24.00 | 2021-02-01 |
| Emb Neural Text to Speech | Emb Neural Text to Speech Characters | 1M | 15.00 | 2026-11-01 |

- Pricing page: free tier F0 "0.5 million characters free per month".
- Transparency note: prebuilt neural voice offers "over 400 options in more than 140 languages and locales"; custom
  neural voice is "a Limited Access" feature, and "Customers must get sufficient consent under all relevant laws and
  regulations from the voice talent". The terms on who owns or may distribute the generated audio were not found on
  the pages read [NEEDS VERIFICATION: Microsoft Product Terms].

## Edge's online voices (`edge-tts`)

- The README: "lets you use Microsoft Edge's online text-to-speech service from Python"; "Custom SSML isn't supported,
  because the service only accepts the SSML that Microsoft Edge itself generates"; options `--rate`, `--volume`,
  `--pitch`. It claims no affiliation with Microsoft and states no terms of use. Whether Microsoft permits this use of
  the Edge service, or the redistribution of its output, is not stated anywhere read [NEEDS VERIFICATION].

## ElevenLabs

- Plans (monthly): Free $0, 10k credits, no commercial licence listed; Starter $6, 30k; Creator $22, 121k; Pro $99,
  600k; Scale $299, 1.8M; Business $990, 6M. Commercial licence included from Starter up.
- API credit cost: Multilingual v2 and v3 "1 credit per character"; Flash 0.5 credit per character.
- Terms (Last Updated: 09 October 2026): "you retain all rights in and to your Output"; free users "may only use the
  Services for non-commercial purposes"; Output "always subject to these Terms and our Prohibited Use Policy".

## OpenAI

- Prices: `tts-1` "$15.00 / 1M characters"; `tts-1-hd` "$30.00 / 1M characters"; `gpt-4o-mini-tts` text $0.60 and audio
  $12.00 per 1M tokens.
- Guide: "The tts-1, tts-1-hd, and gpt-4o-mini-tts models are deprecated and will shut down on January 6, 2027."
  "Migrate to gpt-realtime-2.1-mini using the Realtime API."
- Guide: "provide a clear disclosure to end users that the TTS voice they are hearing is AI-generated and not a human
  voice." 13 built-in voices; WAV and 24 kHz PCM output; custom voices "from a speaker's consent recording".

## Google Cloud Text-to-Speech

| Voice type | Free per month | Price |
|---|---|---|
| Standard | 4M characters | US$4 per 1M characters |
| WaveNet | 4M characters | US$4 per 1M characters |
| Neural2 | 1M characters | US$16 per 1M characters |
| Studio | 1M characters | US$160 per 1M characters |
| Chirp 3: HD | 1M characters | US$30 per 1M characters |
| Instant custom voice | none | US$60 per 1M characters |

- Gemini TTS is priced per token, no free use: Gemini 2.5 Flash TTS $0.50 per 1M text tokens and $10.00 per 1M audio
  tokens; "Audio tokens correspond to 25 tokens per second of audio."

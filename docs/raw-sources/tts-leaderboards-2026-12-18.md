# TTS listening leaderboards: Artificial Analysis Speech Arena and TTS Arena V2 (#2161)

- **Source:** read with WebFetch (a page-to-markdown tool; rows are as the tool returned them) on 2026-12-18:
  `https://artificialanalysis.ai/text-to-speech/leaderboard`, and TTS Arena V2's JSON at
  `https://tts-agi-tts-arena-v2.hf.space/api/leaderboard` (the Space page `https://huggingface.co/spaces/TTS-AGI/TTS-Arena-V2`
  and its `/leaderboard` page rendered no rows to the tool). Neither page gives a snapshot date; both were read on
  2026-12-18.
- **Saved:** 2026-12-18.
- **Game build:** none.

## What they measure

- **Artificial Analysis:** Elo from blind votes; listeners hear two samples of the same text and pick the more natural.
  Each provider's own voices; Zonos-v0.1 anchored at 1000; 95% confidence intervals; 111 models, 20 open weights.
  Prices are "the cost of generating 1M characters on the creator's API with default settings".
- **TTS Arena V2:** a Bradley–Terry fit over head-to-head votes, sorted by a conservative lower bound; a model needs
  100 votes to appear. The JSON has an `elo` field, a vote count and an `open` flag per row. Four entries were suspended
  for "vote manipulation".

Neither tests audio-description narration; both test general naturalness on short texts.

## Artificial Analysis rows read

| Model | Rank | Elo | 95% CI | Samples |
|---|---|---|---|---|
| Eleven v4 | 4 | 1342 | 1329–1355 | 3,698 |
| Gemini 3.8 Flash TTS | 9 | 1287 | 1276–1298 | 4,695 |
| Azure HD 2.5 (Microsoft) | 34 | 1158 | 1148–1168 | 3,888 |
| OpenAI TTS-1 HD | 48 | 1109 | 1099–1119 | 4,298 |
| Phonon 31M (English) | 50 | 1105 | 1093–1117 | 2,372 |
| Eleven Multilingual v2 | 57 | 1091 | 1081–1101 | 7,946 |
| OpenAI TTS-1 | 58 | 1089 | 1079–1099 | 6,763 |
| Google Chirp 3: HD | 70 | 1062 | 1051–1073 | 3,787 |
| Kokoro 82M v1.0 | 73 | 1060 | 1050–1070 | 5,799 |
| Azure Neural (Microsoft) | 86 | 1033 | 1013–1053 | 1,156 |
| Chatterbox | 91 | 1021 | 1010–1032 | 4,972 |
| XTTS v2 | 102 | 914 | 899–929 | 2,877 |
| StyleTTS 2 | 107 | 884 | 869–899 | 2,907 |

Not on the page: Piper, Orpheus, Dia, CSM, F5, gpt-4o-mini-tts. Other open-weight rows the tool listed include Fish
Audio Drama 3 (rank 11, 1280), Voxtral TTS (54, 1096), Higgs Audio V3 (87, 1030), VibeVoice 1.5B (95, 957); the tool
identified open weights by repository links, not a page label [NEEDS VERIFICATION].

## TTS Arena V2 rows read (rank, model, score, votes, `open`)

- 1 Aurora 1694, 380, false; 3 MiniMax Speech 02 HD 1584, 2049, false; 5 Gradium TTS 2026.10 1602, 208, false;
  11 Eleven v3 1557, 428, false; 20 Eleven Multilingual v2 1522, 1993, false.
- 25 Chatterbox 1489, 2565, false; 28 Kokoro v1.0 1476, 1850, true; 32 Magpie Multilingual 1445, 1622, false;
  40 CosyVoice 2.0 1380, 426, true; 42 StyleTTS 2 1370, 163, false.
- Not listed: Piper, XTTS-v2, F5, Orpheus, Dia, CSM, Phonon, any Azure, OpenAI or Google voice.

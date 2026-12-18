# Kokoro, Phonon 31M or Piper's public-domain voice can voice the movie narration clips; the non-commercial models can't ship

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018). Only the
  movie facts depend on it, and they come from
  [movie-playback-speed-and-tint-static.md](movie-playback-speed-and-tint-static.md). Everything else is third-party
  sources and our own `src/` on `main` at `2942bb07`.
- **Method:** none of ADR 0002's rows: reading primary third-party sources (model cards, licence files, pricing pages,
  leaderboards, guidance) and our own source. Nothing was installed, downloaded or run.
- **Sources:** [tts-open-models-licences-2026-12-18.md](../raw-sources/tts-open-models-licences-2026-12-18.md),
  [tts-cloud-pricing-and-terms-2026-12-18.md](../raw-sources/tts-cloud-pricing-and-terms-2026-12-18.md),
  [tts-leaderboards-2026-12-18.md](../raw-sources/tts-leaderboards-2026-12-18.md),
  [acb-tts-in-audio-description-2026-12-18.md](../raw-sources/acb-tts-in-audio-description-2026-12-18.md),
  [kokoro-model-card-2026-12-18.md](../raw-sources/kokoro-model-card-2026-12-18.md),
  [kokoro-voices-md-2026-12-18.md](../raw-sources/kokoro-voices-md-2026-12-18.md),
  [kokoro-repo-state-2026-12-18.md](../raw-sources/kokoro-repo-state-2026-12-18.md),
  [kokoro-github-licence-issues-2026-12-18.md](../raw-sources/kokoro-github-licence-issues-2026-12-18.md),
  [rocm-windows-pytorch-2026-12-18.md](../raw-sources/rocm-windows-pytorch-2026-12-18.md); earlier
  [kokoro-licence-2026-11-24.md](../raw-sources/kokoro-licence-2026-11-24.md),
  [piper-licence-2026-11-24.md](../raw-sources/piper-licence-2026-11-24.md) and the #961 page
  [offline-narration-voice.md](../contributors/explanation/offline-narration-voice.md)
- **Functions:** none

For #2161: which voice renders the pre-recorded description clips for the anime movies. Per the maintainer's decision
of 2026-12-18, a clip that fits the dialogue gap after its moment plays about half a second before the moment without
pausing, and only a clip that doesn't fit pauses the movie. So the clip's length must be known, which pre-rendering
gives. Ranked: **1. Kokoro-82M**, **2. Phonon 31M**, **3. Piper with the public-domain `cori` voice**. All three are
free and local and small enough to expect CPU use (documented for Phonon; `[NEEDS VERIFICATION]` for Kokoro and
Piper). The models whose terms say non-commercial (XTTS-v2, F5-TTS, Voxtral TTS, Phonon 40m,
Piper's `hfc_female`) can't ship in a GPL-3.0 mod. Every source was read on 2026-12-18; the raw sources hold the URLs.

## Evidence

### What a clip has to fit: how the mod plays its own sounds today

- **One mixer, one stream.** `CueMixer` (`src/Metaphor.Core/Cues/CueMixer.cs`, ADR 0019) sums every mod sound into
  one 16-bit stereo waveOut stream at 44.1 kHz (`CueWave.SampleRate`), four 20 ms buffers. It has two one-shot cue
  channels (`CueChannels = 2`). `CuePlayer` drops a cue that finds every cue channel busy or four already waiting,
  "since a cue heard late would describe the wrong moment".
- **Recorded sounds.** `CueSample` (`src/Metaphor.Core/Cues/CueSample.cs`) reads a WAV that is 16-bit PCM, mono or
  stereo (folded to mono), at 44.1 kHz and at most `MaxMilliseconds = 10_000`. It's scaled "without peak
  normalisation", so each file keeps the loudness it was made with. Volume is the master `soundCueVolume` times a
  per-kind slider in `limits.cues` (`CueVolumes`).
- **Ducking today.** `VolumeDuck` (`src/Metaphor.Core/Audio/VolumeDuck.cs`, #927) lowers the game process's whole
  Windows session to `DuckedShare = 0.3` and writes a marker so a crash can't leave the game quiet.
  `GameSessionVolume` (`src/Metaphor.Hooks/GameSessionVolume.cs`) notes that "the mod runs in the game's process".
- **The movie side** ([movie finding](movie-playback-speed-and-tint-static.md)): four stereo 48 kHz tracks in each movie it
  read (music, effects, Japanese, English; the other movies `[NEEDS VERIFICATION]` there); no speed change mid-play; a pause by id through `MoviePause` that the mod already
  uses. Whether a pause silences the movie's audio is `[NEEDS VERIFICATION]` there. Mana's per-track volume
  (`criManaPlayer_SetVolume`) isn't located in the game.

**How clips would play.** This is a reading of the code above; nothing was built.

- **Format:** 16-bit PCM WAV, mono, 44.1 kHz, so `CueSample` loads it unchanged. Resample each model's output (its own
  rate `[NEEDS VERIFICATION]` per model) offline. A sentence over 10 s is refused today, so either the card writers keep
  each cue under about 9 s of speech, or the narration loader gets its own limit. One file per cue, named by scene and
  cue, with its length in milliseconds written next to it, so the mod can decide "fits the gap or pauses" without
  decoding audio.
- **A channel of its own:** narration on its own mixer voice, not one of the two one-shot channels, so a mark or hit
  sound can't drop a description, and a description can't drop them.
- **Loudness:** set offline, since the loader doesn't normalise. ACB asks to "Comply with loudness standards (e.g.,
  EBU R128, ATSC A/85)" ([ACB](../raw-sources/acb-tts-in-audio-description-2026-12-18.md)). So measure every clip to
  one integrated loudness and one true-peak ceiling in the render tool (the target is a maintainer question), and add
  a `narrationVolume` slider beside the others in `limits.cues`.
- **Ducking:** ACB: "Use techniques such as audio ducking when appropriate to prevent program audio from overpowering
  the description." There are three ways. (a) **No duck for clips in a gap**: they sit between voiced lines, and the
  music and effects stay at their level. (b) **The existing whole-session duck.** The mod's waveOut stream is opened in
  the same process, so it likely shares the session and would duck with the movie `[NEEDS VERIFICATION]`. The clip
  would need a matching boost, or its own session (waveOut can't name one; WASAPI can). (c) **Mana's track volume**,
  which could lower only music and effects; it isn't located. A clip that pauses the movie needs no duck if the pause
  silences the movie (unverified, above).

### The comparison

Prices are per 1 million characters. For scale: 1,000 cues of about 120 characters each is 120,000 characters, an
estimate, not a count (the cards aren't written yet).

| Option | Licence of model and weights; may we ship its audio in a GPL-3.0 mod? | Cost | Hardware | Quality for narration (leaderboards) | Control | Languages | Maturity |
|---|---|---|---|---|---|---|---|
| **Kokoro-82M** | Apache-2.0 weights and code; the card puts no condition on output. Training may include synthetic audio from closed providers `[NEEDS VERIFICATION]`. **No licence is given for any English voice** in `VOICES.md`. | Free, local | 82M parameters, small enough for a CPU `[NEEDS VERIFICATION]` speed on this PC | AA Elo 1060 (rank 73 of 111); TTS Arena V2 1476 (rank 28, highest row marked open of those read) | `speed` argument; per-word phonemes by `[Name](/phonemes/)`; fixed voice embeddings (`af_heart` A, `af_bella` A-, `bf_emma` B-) | Card: 8 languages; README lists 9 lang codes (a, b, e, f, h, i, j, p, z), with US and UK English | v1.0 Jan 2025; repo last push 2025-08-06, no releases, 191 open issues |
| **Phonon 31M** (Gradium) | Apache-2.0 for "weights, tokenizer and voices", runtime MIT or Apache-2.0. Training data and how the catalogue voices were made: not stated. | Free, local | 64.5 MB 8-bit file; runs on a laptop CPU, 3.7x real time on a Raspberry Pi 5 (vendor) | AA Elo 1105 (rank 50), above Kokoro; not on TTS Arena (the vendor's closed model is) | Text normalisation by `lang`; speed control and phoneme or lexicon input: not documented | English only (the multilingual 40m is CC BY-NC) | Released 2026-10-20; new |
| **Piper + `en_GB/cori`** | Engine GPL-3.0-or-later; `cori` is "public domain" (LibriVox). Piper "takes no position" on output. Other voices vary: `hfc_female` is CC BY-NC-SA. | Free, local | CPU, fast `[NEEDS VERIFICATION]` | Not on either board | espeak-ng phonemes; speed and phoneme input `[NEEDS VERIFICATION]` (not on pages read) | About 39 languages (count unverified), per voice | v1.9.2 on 2026-12-15, active |
| Pocket TTS (Kyutai; Phonon builds on it) | Weights CC BY 4.0, so attribution travels with them `[NEEDS VERIFICATION]` whether to the audio too; preset voices come from folders such as `ears` and `vctk` whose per-voice licences weren't read | Free, local | 100M; "~6x real-time" on a MacBook Air M4 CPU (vendor) | Not on either board | 26 preset voices; cloning from any WAV | English, French, German, Portuguese, Italian, Spanish | Training code August 2026 |
| StyleTTS 2 | MIT code; the pretrained models require telling listeners the speech is synthesised and using only consenting voices, but both conditions apply only to voices outside the training set, so its LJSpeech and LibriTTS voices are exempt. | Free, local | PyTorch, GPU preferred `[NEEDS VERIFICATION]` | AA 884 (rank 107); Arena 1370 | Style vectors; English PL-BERT only | English | Last push 2024-08-10 |
| XTTS-v2 (Coqui) | **CPML 1.0.0: non-commercial, and the limit names "the model or its output"**; no commercial route described | Free, but can't ship | GPU `[NEEDS VERIFICATION]` | AA 914 (rank 102) | Cloning from a 6 s clip | 17 | Original repo last push 2024-08; idiap fork active (v0.29.0) |
| F5-TTS | Code MIT; **weights CC BY-NC 4.0** (Emilia) | Can't ship | GPU `[NEEDS VERIFICATION]` | Not listed | Reference-voice cloning | Not stated on the card | Active (1.2.0, 2026-11-26) |
| Voxtral TTS (Mistral) | **CC BY-NC 4.0**, inherited from its reference voices | Can't ship; paid API instead | >= 16 GB GPU | AA 1096 (rank 54) | 20 preset voices | 9 | Mar 2026 |
| Orpheus 3B | Card says Apache-2.0, but it's built on Llama 3.2 3B `[NEEDS VERIFICATION]` that Llama's licence doesn't bind it | Free, local | 3B LLM, GPU `[NEEDS VERIFICATION]` | Not listed | Emotion tags; conversational | English | Repo last push 2025-12 |
| Chatterbox | MIT, but **"retired research and is no longer maintained"** since August 2026; every output carries a Perth watermark | Free, local | 500M; Nano runs on a CPU | AA 1021 (rank 91); Arena 1489 | `exaggeration`, `cfg_weight`; Turbo needs a reference clip (cloning) | Multilingual V3: 23 | Retired |
| Sesame CSM-1B | Apache-2.0 | Free, local | CUDA examples | Not listed | No fixed voice; "sounds best when provided with context" (conversation) | English | Last push 2025-05 |
| Dia-1.6B | Apache-2.0 | Free, local | ~10 GB VRAM, "tested on only GPUs (… CUDA 12.6)" | Not listed | Two-speaker dialogue tags; a new voice every run unless prompted or seeded | English | Last push 2025-11 |
| Azure neural voices | Paid service; distribution terms for the audio `[NEEDS VERIFICATION]` (Product Terms not read) | $15 neural, $22 HD; 0.5M characters free per month | Cloud | AA: Azure Neural 1033 (rank 86), Azure HD 2.5 1158 (rank 34) | SSML (speed, emphasis, phonemes, lexicons) `[NEEDS VERIFICATION]` on a saved page | 140+ locales | Mature |
| Edge voices via `edge-tts` | Third-party client of Edge's online service; no terms from Microsoft found for this use | Free | Cloud | `[NEEDS VERIFICATION]`, not on either board | Rate, pitch, volume; "Custom SSML isn't supported" | as Azure | Unofficial |
| ElevenLabs | Paid plans include a commercial licence; "you retain all rights in and to your Output"; free plan non-commercial only | $22 a month for 121k credits (1 credit per character on v2 and v3) | Cloud | AA: v4 1342 (rank 4); Arena: v3 1557 | Voice library and cloning; see consent below | Many | Mature |
| OpenAI TTS | Requires "a clear disclosure to end users that the TTS voice they are hearing is AI-generated". `tts-1`, `tts-1-hd` and `gpt-4o-mini-tts` shut down on 2027-01-06. | `tts-1` $15, `tts-1-hd` $30 | Cloud | AA: TTS-1 HD 1109 (rank 48) | `instructions` prompt for tone and speed | Follows Whisper's | Being replaced |
| Google Cloud TTS | Paid service; output terms not read `[NEEDS VERIFICATION]` | Neural2 $16, Chirp 3: HD $30 (1M free per month); Studio $160 | Cloud | AA: Chirp 3: HD 1062 (rank 70); Gemini 3.8 Flash TTS 1287 (rank 9) | SSML on some types `[NEEDS VERIFICATION]` | Many | Mature |

**Licence reasoning.** Ground rule 4 and ADR 0005 let a release ship "our code, our data, and third-party libraries
under GPL-3.0-compatible licences". A clip is our data only if nothing attaches terms to it. The GPL lets anyone
redistribute or sell the mod, so a non-commercial term, on the weights or on the output, can't be passed on with it.
CPML says that outright for output. For the CC BY-NC weights (F5, Voxtral, Phonon 40m) the clips' status is untested.
They are excluded to be safe. This is a reading of the texts, not legal advice.

**Hardware.** Phonon 31M is documented as running on a laptop CPU; Kokoro (82M) and Piper are small enough to expect
the same, `[NEEDS VERIFICATION]` on this PC. So the GPU likely doesn't matter for the top three. For the GPU models: the maintainer's PC has an AMD RX 9070 with 16 GB (the maintainer's own note, not a saved source). AMD's
Windows matrix lists the RX 9070 for PyTorch 2.9 on ROCm 7.2.1, but "the entire ROCm stack is not yet supported on
Windows" ([AMD](../raw-sources/rocm-windows-pytorch-2026-12-18.md)). Dia states CUDA only, and CSM's compile path needs
CUDA. Whether each runs on ROCm under Windows is `[NEEDS VERIFICATION]`.

**Quality evidence is weak for this job.** Both boards measure general naturalness from blind A/B votes on short texts
([leaderboards](../raw-sources/tts-leaderboards-2026-12-18.md)), not calm audio description, and neither gives a
snapshot date (read 2026-12-18). Piper isn't on either. A by-ear comparison on our own sentences decides it, as #961's
page planned.

### Audio description norms

- **ACB's adopted TTS guidelines** ([saved](../raw-sources/acb-tts-in-audio-description-2026-12-18.md)): human voice
  is "the preferred mode" (Resolution 2021-22). TTS is for when "human-voiced narration is not feasible due to
  logistical or production constraints", not "purely as a cost-saving measure". A volunteer GPL mod with thousands of
  clips that are re-rendered whenever a card changes arguably meets that; the maintainer judges. The guidelines also
  ask for "Natural, human-like intonation", "natural pausing and breathing patterns", "Accurate pronunciation of
  names, places", tone that matches the scene, ducking and R128 loudness. They ask to "Clearly inform audiences when
  TTS is used". And: "All TTS-generated AD must be reviewed by human experts, including blind and low-vision
  professionals."
- **DCMP:** "Description voicers should match the style, tone, and pace throughout the program", and the voice should be
  distinguishable from the program's. DCMP says nothing on synthetic voices.
- **Consistency and pace:** a fixed preset voice and a fixed speed render every clip alike. Changing speed per clip to
  squeeze into a gap goes against "match the … pace throughout". Pausing the movie is the fallback the maintainer's
  decision already gives.

### Voice cloning and consent

- Never clone a real person, and never a game voice actor. Use a model's preset voices only. Every model that can clone
  forbids doing it without consent: CSM, Dia, Phonon and Pocket TTS say so in their cards, StyleTTS 2 makes it a
  condition, and OpenAI and Azure require a consent recording.
- Where a preset voice came from is part of the consent question. Kokoro names no source for its English voices, and its training may include synthetic audio from closed providers
  `[NEEDS VERIFICATION]`. Phonon
  doesn't say how its catalogue voices were made. Piper's `cori` is a LibriVox reader's public-domain recordings.
  ElevenLabs' library voices weren't checked `[NEEDS VERIFICATION]`.
- Chatterbox stamps a Perth watermark into every file. That's harmless to a listener, but it's a vendor mark in shipped
  data.

### Ranking

1. **Kokoro-82M.** The best-graded open voice that is free and runs locally (the highest row marked open among the TTS Arena V2 rows read). It has the
   pronunciation control the fantasy names need (inline phonemes) and a speed setting, and it was #961's pick. The
   blocker: no English voice has a stated licence (and the training data may include closed providers' synthetic audio), so this needs the maintainer's call or an answer from its author.
   It's also unmaintained since 2025-08, but a pinned tool doesn't need upkeep.
2. **Phonon 31M.** The only small open model whose voices are licensed outright (Apache-2.0), and it ranks above Kokoro
   on Artificial Analysis. But it's two months old, has no documented speed or phoneme control, and is English only.
   A fantasy-name lexicon would have to be respellings.
3. **Piper with `en_GB/cori`.** The cleanest provenance: a GPL engine, a public-domain voice and an active project. It
   has espeak-ng phonemes and many languages for later. It's likely the flattest of the three and has no leaderboard
   evidence.

If a cloud voice is acceptable, Azure's neural voices fit best: SSML lexicons, 140+ locales, and the 0.5M free
characters a month likely cover the whole job. But its output terms are unread, and it's a service, not a pinned tool.

### Questions for the maintainer

1. Kokoro's English voices have no stated licence. Ship them anyway, ask the author, or rank Phonon or Piper first?
2. Local only, or may a cloud service render the clips if its terms allow shipping (Azure free tier, ElevenLabs
   Creator)? And is ACB's "not feasible" test met, in your judgement?
3. One voice: which accent (US or UK), and is a female or male voice preferred? Name a by-ear shortlist: Kokoro
   `af_heart`, `bf_emma`; a Phonon voice; Piper `cori`.
4. The speed: one fixed rate for every clip (DCMP's consistent pace), or a small per-clip range to fit gaps?
5. The loudness target and true-peak ceiling for clips, and whether they duck the movie: (a) not at all in gaps, (b)
   the session duck with a boost or a separate session, or (c) locate Mana's track volume first?
6. Clip size and where clips live: about 88 KB a second as 44.1 kHz mono WAV, so 1,000 four-second clips is about
   350 MB (an estimate), and the repository refuses files over 1 MB. Commit them, render them at package time from a
   pinned model, or compress them (a decoder would be a new library under ADR 0005)?
7. Does the 10 s `CueSample` cap stay as a card-writing rule, or does narration get its own longer loader?
8. Disclosure: where does the mod say the descriptions use a synthetic voice (ACB and OpenAI ask for one; Phonon's
   card says "Tell listeners when speech is synthetic where that matters to them")? In the settings description, the README, `CREDITS.md`?
9. Who reviews the clips by ear before release (ACB asks for blind and low-vision reviewers), and is a Whisper
   transcript check of names required (#961's page)?

## Steps

1. Read issue #2161 and its 2026-12-18 maintainer comment with `gh issue view 2161`.
2. Read `CueMixer.cs`, `CueSample.cs`, `CuePlayer.cs`, `WaveOutput.cs`, `CueVolumes.cs`, `VolumeDuck.cs` and
   `GameSessionVolume.cs` on `main` at `2942bb07` (grep for the constants named above).
3. Fetch each source listed in the raw sources with WebFetch on 2026-12-18, and run `gh api repos/<repo>` and
   `gh api repos/<repo>/releases/latest` for the maintenance table.
4. Nothing was installed or run. Every speed, quality and pronunciation claim beyond the sources waits for the by-ear
   test, after the maintainer chooses which tools to try.

## Update 2026-12-18: may the mod ship audio from Kokoro `af_heart` and `af_sarah` blended 70/30? (#2161)

Method: primary sources only, read with curl and `gh api` on 2026-12-18; no weights or voice files were downloaded and
nothing was run. Hugging Face head `f3ff3571791e39611d31c381e3a41a3af07b4987`; GitHub `hexgrad/kokoro` last commit
2025-08-06. Sources: the four `kokoro-*-2026-12-18.md` files above.

**Verdict: unclear.** Nothing found forbids it, and nothing found allows it for these two voices in so many words. Only
the author can settle it, and the author hasn't answered anyone in the 9 open issues asking the same thing.

What the sources settle (new beyond the section above):

- **The card is explicit about training data.** It says the audio was "permissive/non-copyrighted", and lists as examples
  public-domain audio, audio under Apache or MIT, and "Synthetic audio generated by closed TTS models from large
  providers", with a footnote that no synthetic audio from open TTS models or "custom voice clones" was used. So closed
  providers' output *is* in the training set (the earlier "may include" is now a stated fact); which provider and under
  what terms is not named. The footnote links the US Copyright Office's AI guidance, which suggests the author's reasoning
  is copyright, not the providers' terms of service `[NEEDS VERIFICATION: that is my inference, the card doesn't say it]`.
- **The only named datasets don't touch these voices.** Koniwa `tnc` (CC BY 3.0, under 1 hour) and SIWIS (CC BY 4.0, under
  11 hours) are listed as CC BY, and `VOICES.md` marks only Japanese and French voices as CC BY. `af_heart` and `af_sarah`
  have no licence cell and no named source. `af_heart` has no target quality or duration; `af_sarah` is graded C+ with a
  1 to 10 hour band. Neither voice's provenance is stated anywhere.
- **No licence or terms exist for the voices or the output beyond Apache-2.0.** The card says "With Apache-licensed
  weights, Kokoro can be deployed anywhere from production environments to personal projects", and "Kokoro has been
  deployed in numerous projects and commercial APIs. We welcome the deployment of the model in real use cases." It has no
  output clause. The Hugging Face repo has no `LICENSE` file (404) and its discussions are disabled; the GitHub repo has
  an Apache-2.0 `LICENSE`, no discussions, and its README repeats the same line. Apache-2.0 has no output restriction and
  is GPL-3.0-compatible, so the model and code are fine for a GPL-3.0 mod; the open question is only whether the voice
  files' training audio carries terms we can't see.
- **Blending doesn't change the question.** A 70/30 mix of two voice vectors is a derived vector built from `af_heart` and
  `af_sarah`; both carry the same unknown provenance. We'd ship only the rendered audio, not the vectors.
- **The author is silent.** Issues #219, #376, #379, #385, #388, #394, #409, #412 and #413 (2025-06 to 2026-12-18) ask
  for per-voice provenance or commercial-output terms, including #376 and #409 for `af_heart` by name. All are open with no
  reply from `hexgrad`. A commenter in #376 reads the card as meaning OpenAI or ElevenLabs audio and "wouldn't consider
  it safe outside a personal project", and the asker of #376 dropped Kokoro for that reason. That is opinion; the card
  names no provider. The repo's last commit was 2025-08-06, so an answer is unlikely.
- **No well-known open project shipping Kokoro-generated audio was found.** A web search found only projects packaging the
  model or voice files (for example a GGUF conversion with the 54 voices and `kokoro-js`), none with a primary source
  saying their shipped audio is cleared. `[NEEDS VERIFICATION]` if one exists.

What would settle it: a written answer from the author (unlikely), or the maintainer accepting the residual risk: a free
GPL-3.0 mod shipping short clips is the low end of the risk the card's own "commercial APIs" line addresses, but
AGENTS.md rule 1 says we don't state it as cleared. If the maintainer accepts it, the mod should say in `CREDITS.md` and
the README that the voice is Kokoro-82M `af_heart` and `af_sarah` (70/30), Apache-2.0 model, with voice provenance not
stated by its author. Piper `cori` (public domain) or Phonon 31M (voices licensed Apache-2.0) remain the fallbacks with
no such gap.

### Draft question for the author (not sent)

Where to post: a new issue on `hexgrad/kokoro` (there are no discussions), or the Discord linked on the model card.

> Hello, and thank you for Kokoro. I maintain a free, GPL-3.0 accessibility mod for a single-player video game. I'd like
> to ship short audio clips (narration of cutscene descriptions for blind and low-vision players) generated locally
> from Kokoro-82M v1.0 (revision f3ff3571) with a 70/30 blend of the `af_heart` and `af_sarah` voices. I'd ship only the
> rendered audio, not the model or voice files. Three questions:
> 1. May audio generated with these voices be redistributed in a free, open-source project, and is any credit or
>    notice wanted beyond "Kokoro-82M, Apache-2.0"?
> 2. The model card says training data included synthetic audio from closed TTS models. Does any provider's terms
>    restrict the redistribution of audio generated by the voices trained on it, to your knowledge, and does that
>    apply to `af_heart` and `af_sarah`?
> 3. Were these two voices trained on data you can describe as public-domain, openly licensed, or synthetic?
> A short answer in the issue is enough. I'd record it in our docs as your statement. Thanks.

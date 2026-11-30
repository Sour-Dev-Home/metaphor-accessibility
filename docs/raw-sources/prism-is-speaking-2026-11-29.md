# Prism v0.18.3: can the caller tell speech is still going or finished?

- **Source:** https://github.com/ethindp/prism at tag `v0.18.3` (not main): `include/prism.h`, and
  `source/backends/{nvda,jaws,zoom_text,onecore,sapi}.cpp`. Fetched with
  `gh api -H "Accept: application/vnd.github.raw" "repos/ethindp/prism/contents/<path>?ref=v0.18.3"`.
- **Licence:** MPL-2.0 (ADR 0005). Short excerpts only.
- **Saved:** 2026-11-29
- **Game build:** not applicable (library API).

## Public API (`include/prism.h`)

A polling query exists. No "finished" event or speech-end callback exists in the header. The only callback type on the
speak path, `PrismAudioCallback`, receives audio samples and belongs to `speak_to_memory`, not to `speak`.

```c
PRISM_BACKEND_SUPPORTS_IS_SPEAKING = (1ULL << 6),
PRISM_API ... PrismError PRISM_CALL
    prism_backend_is_speaking(PrismBackend *backend, bool *PRISM_RESTRICT out_speaking);
```

`prism_backend_get_features(backend)` returns the feature bits, so support is checkable at run time.

## Per backend (`source/backends/*.cpp` at v0.18.3)

| Backend | `SUPPORTS_IS_SPEAKING` | What `is_speaking()` reads |
| --- | --- | --- |
| NVDA | Only if the running NVDA exposes the `NvdaController3` RPC interface (older NVDA: bit unset, `NotImplemented`) | `nvdaController_isSpeaking` |
| JAWS | No. Features are `SPEAK`, `BRAILLE`, `OUTPUT`, `STOP` | none |
| ZoomText | Yes | `IVoice::get_Speaking` of the current voice |
| OneCore | Yes | `current_state == MediaPlaybackState::Playing` of its media player |
| SAPI | Yes | `ISpVoice::GetStatus`, `dwRunningState == SPRS_IS_SPEAKING` |

Excerpts:

```cpp
// nvda.cpp: set only when the server has the NvdaController3 interface
if (server_supports_interface(handle, nvdaController_NvdaController3_v1_0_c_ifspec))
  features |= SUPPORTS_IS_SPEAKING;
...
if (!supports_is_speaking.test()) return std::unexpected(BackendError::NotImplemented);
```

```cpp
// jaws.cpp
features |= SUPPORTS_SPEAK | SUPPORTS_BRAILLE | SUPPORTS_OUTPUT | SUPPORTS_STOP;
```

```cpp
// sapi.cpp
return status.dwRunningState == SPRS_IS_SPEAKING;
// onecore.cpp
return current_state == MediaPlaybackState::Playing;
```

## Not established from this source

How reliable each query is while several utterances are queued, or in the gap between two queued utterances, was not
tested; that needs a run with the game and each backend `[NEEDS VERIFICATION]`.

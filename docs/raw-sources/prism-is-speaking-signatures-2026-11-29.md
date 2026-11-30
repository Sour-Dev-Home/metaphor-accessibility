# Prism v0.18.3: the signatures of `prism_backend_get_features` and `prism_backend_is_speaking` (#1109)

- **Source:** <https://github.com/ethindp/prism> (MPL-2.0), tag `v0.18.3` = commit
  `94329ebeccbaee7f70b3494a290c9dfaac0184ee` (the tag pinned in `src/Metaphor.Hooks/prism.json`), read with
  `gh api -H "Accept: application/vnd.github.raw" "repos/ethindp/prism/contents/<path>?ref=v0.18.3"` for
  `include/prism.h`, `source/prism.cpp` and `source/backends/nvda.cpp`.
- **Saved:** 2026-11-29
- **Game build:** none (this note is about a third-party library)
- Read only; nothing here was heard. Complements `prism-is-speaking-2026-11-29.md` (which backends set the bit).

## `include/prism.h`

```c
#include <stdbool.h>                                              // line 9
...
PRISM_BACKEND_SUPPORTS_IS_SPEAKING = (1ULL << 6),                 // line 289
...
PRISM_API PRISM_NODISCARD PRISM_NONNULL(1) uint64_t PRISM_CALL    // lines 386-387
    prism_backend_get_features(PrismBackend *backend);
...
PRISM_API PRISM_NODISCARD PRISM_NONNULL(1, 2) PrismError PRISM_CALL   // lines 422-424
    prism_backend_is_speaking(PrismBackend *backend,
                              bool *PRISM_RESTRICT out_speaking);
```

`PRISM_CALL` is `__cdecl` on Windows; `PRISM_OK` is 0. `bool` is C's `_Bool`, one byte with MSVC.

## `source/prism.cpp`

```cpp
prism_backend_get_features(PrismBackend *backend) {
  return backend->impl->get_features().to_ullong();
}
...
prism_backend_is_speaking(PrismBackend *backend, bool *PRISM_RESTRICT out_speaking) {
  const auto r = backend->impl->is_speaking();
  if (!r)
    return to_prism_error(r.error());
  *out_speaking = *r;
  return PRISM_OK;
}
```

`*out_speaking` is written only on success.

## `source/backends/nvda.cpp`

`get_features()` builds an RPC binding to NVDA on each call and sets `SUPPORTS_IS_SPEAKING` when the server exposes
`NvdaController3`; `initialize()` records the same test in `supports_is_speaking`, and `is_speaking()` returns
`NotImplemented` without it. So the bit is worth reading once per backend instance, after `initialize`.

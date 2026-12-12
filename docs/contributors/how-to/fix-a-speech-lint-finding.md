# Fix a speech-lint finding

The speech linter (#1947) reads every phrase template in `src/` and flags lines that are hard to listen to. It runs as
`SpeechLintTests` in `tests/Metaphor.Architecture.Tests`, so every check runs it (its tests take about a second here). It fails only on
findings missing from `tests/Metaphor.Architecture.Tests/speech-lint-baseline.txt`. For words lost to cuts and timing in
a real session, use [measure speech timing](measure-speech-timing.md) instead; the linter doesn't cover that.

## The rules

- `key-fact-late`: more than 6 label words come before the first value or name. Put the value first.
- `inconsistent-wording`: HP against its maximum written by hand. Go through `HpWording.Of`, so full HP is "550 max",
  never "550 of 550" (#1287). A percent written `{n}%` or a level written `Lv {n}` is flagged too: the mod says
  "percent" and "level" in full (the survey for #1949 found no other quantity worded two ways).
- `too-long-for-frequency`: more than 10 words in a method that fires on every cursor move, step, target, turn or tick
  (a method named `OnCursor...`, `Step`, `Tick`, `OnTurn...`, `...Changed` and so on; a property, field or setting
  description never counts). Shorten it, or say the long part once.
- `redundant-repeat`: several lines in one file open with the same screen name (two to four words, ending in a full
  stop or comma; not a key list, a condition or a label ending in a colon). Say it once, on open.

The failure message gives `file:line`, the rule and the phrase. A rule reads templates, not the numbers filled in, so it
can be wrong.

## Fix it

Change the phrase (and its test, if one asserts the text), then run
`dotnet test tests/Metaphor.Architecture.Tests --filter SpeechLintTests`.

## Or accept it

If the line is right as it is (a one-off tip that is meant to be long, say), add its baseline line, copied from
`SPEECH_LINT_BASELINE=update dotnet test tests/Metaphor.Architecture.Tests --filter SpeechLintTests`, and say why in the
PR. Every baseline line has a one-line reason in a `# why` comment directly above it; the update keeps the existing
ones and writes `# reason needed` above a new line, which fails until you replace it. The update rewrites the whole
file, so read its diff: a removed line is a finding you fixed (keep it removed), an added line is the one you accept. A baseline line with no finding any more fails too: delete it. A baseline line has no line number, so it survives edits above it.

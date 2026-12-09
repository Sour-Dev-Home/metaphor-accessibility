# Extended audio description: WCAG 1.2.7 and the ACB's game audio description best practices

- **Source:** two documents, both read on the date below.
  - W3C, "Understanding SC 1.2.7: Extended Audio Description (Prerecorded) (Level AAA)", Understanding WCAG 2.2:
    <https://www.w3.org/WAI/WCAG22/Understanding/extended-audio-description-prerecorded.html>, page says "Updated 16
    September 2025". Read with a web fetch.
  - American Council of the Blind, Audio Description Project, "Best Practices for Audio Description in Video Games"
    (Word document): <https://adp.acb.org/sites/default/files/2025-11/AD%20in%20Gaming%20Best%20Practices%20%281%29.docx>,
    linked from <https://adp.acb.org/video-games>. Its document properties give created 2025-04-28, modified
    2025-11-11. Read by unzipping `word/document.xml` locally.
- **Saved:** 2026-12-08.
- **Game build:** none; general accessibility guidance.

## WCAG 2.2, SC 1.2.7 (Understanding document)

- The criterion: "Where pauses in foreground audio are insufficient to allow audio descriptions to convey the sense of
  the video, extended audio description is provided for all prerecorded video content in synchronized media."
- Intent: "This is done by periodically freezing the synchronized media presentation and playing additional audio
  description." "The synchronized media presentation is then resumed."
- "Because it disrupts viewing for those who do not need the additional description, techniques that allow you to turn
  the feature on and off are often provided."
- Example 1, a lecture: "The video is paused between problems, and extended audio description of the professor's
  drawings and gestures is provided; the video is then resumed."
- The page describes freezing or pausing only; it says nothing about slowing the video.

## ACB, Best Practices for Audio Description in Video Games ("Other considerations")

- "If a game allows for variable timing between character dialogue to accommodate for longer segments of Audio
  Description, this should be considered only if it does not break the narrative flow of the scene."
- "If a game includes extended descriptions which are not constrained by timing, players should be permitted to play,
  pause, skip, restart, and replay these descriptions at their discretion."
- On untimed descriptions: "writers should take care to limit their descriptions to a reasonable amount of time for the
  visual element being described."
- The document doesn't mention slowing video.

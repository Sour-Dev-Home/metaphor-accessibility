# Auditory menus: spearcons, spindex, earcons and speech compared (#2283, #2285, #2284)

- **Source:** two full texts and one bibliographic record, read on 2026-12-19:
  1. M. Jeon, B. N. Walker, "Spindex (speech index) improves auditory menu acceptance and navigation performance",
     ACM Transactions on Accessible Computing 3(3), article 10, April 2011, DOI 10.1145/1952383.1952385; the authors'
     copy at
     `https://wirelessrerc.gatech.edu/sites/default/files/publications/walker_et_al_-_spindex_improves_auditory_menu_acceptance_and_navigation_performance.pdf`,
     fetched as a PDF and read as text with `pdftotext` (poppler, MSYS2 mingw64 build).
  2. M. Jeon, B. K. Davison, M. A. Nees, J. Wilson, B. N. Walker, "Enhanced auditory menu cues improve dual task
     performance and are preferred with in-vehicle technologies", AutomotiveUI '09, Essen, 2009; the camera-ready copy
     at `https://sites.lafayette.edu/neesm/files/2011/10/2009AAUI-JeonDavisonNeesWilsonWalker-cameraready.pdf`, read
     the same way.
  3. The Crossref record `https://api.crossref.org/works/10.1177/0018720812450587` for B. N. Walker, J. Lindsay,
     A. Nance, Y. Nakano, D. K. Palladino, T. Dingler, M. Jeon, "Spearcons (speech-based earcons) improve navigation
     performance in advanced auditory menus", Human Factors 55(1), 157-182, 2013 (online 2012-07-02). Abstract read
     through a fetch tool's paraphrase; only the quoted phrase is exact.
- **Saved:** 2026-12-19.
- **Game build:** none; this is auditory display research, not Metaphor: ReFantazio.
- **Not read (unreachable or paywalled):** Walker, Nance and Lindsay, "Spearcons: speech-based earcons improve
  navigation performance in auditory menus", ICAD 2006; Palladino and Walker, "Learning rates for auditory menus
  enhanced with spearcons versus earcons", ICAD 2007, pp. 274-279; Dingler, Lindsay and Walker, "Learnability of sound
  cues for environmental features: auditory icons, earcons, spearcons, and speech", ICAD 2008. Georgia Tech's
  repository (`repository.gatech.edu`) and `core.ac.uk` answered 403 to the fetch tool. The 2013 Human Factors full text
  is paywalled (Sage answered 403). What those three ICAD papers found is quoted below only as source 1 reports it.
  Brewster's earcon guidelines are already saved in
  [`auditory-display-sonification-2026-11-29.md`](auditory-display-sonification-2026-11-29.md).

## 1. Jeon and Walker 2011 (full text)

**Spearcons, defined** (section 2.1.3): "Spearcons are brief sounds that are produced by speeding up spoken phrases,
even to the point where the resulting sound is no longer comprehensible as speech [Walker et al. 2006]." "Spearcons are
easily created by converting the text of a menu item to speech via text-to-speech. This allows the system to cope with
dynamically changing items in menus." "Also, spearcons are easy to learn, whether they are comprehensible as a
particular word or not, because they derive from the original speech [Palladino and Walker 2007]."

**Earcons** (2.1.2): "the arbitrary mapping between earcon and represented item means that earcons can be applied to any
type of menu"; their learning "requires training"; adding a branch makes such menus "brittle" [Walker et al. 2006].

**Performance, as this paper reports earlier work** (2.2.1):

- "Walker et al. [2006] demonstrated that adding spearcons to a TTS menu leads to faster and more accurate navigation
  than TTS-only, auditory icons + TTS, and earcons + TTS menus."
- "in their visuals-off condition, the mean time-to-target with spearcons + TTS was shorter than that with TTS-only,
  despite the fact that adding spearcons made the total system feedback longer" [Palladino and Walker 2008a].
- Earcons: "in a hierarchical menu experiment, participants with earcons could identify their location with over 80%
  accuracy" [Brewster et al. 1996]; "musical timbres are more effective than simple tones" [Brewster et al. 1992].

**Learnability** (2.2.2):

- Brewster et al. [1996]: after the hierarchy was shown with earcons playing, and "only five minutes to learn the earcons
  by themselves", "The results of the study showed 90% accuracy of this task despite the short training sessions."
- Dingler et al. [2008], 20 environmental features, trained until all were identified: "The results showed that
  spearcons are as learnable as speech, followed by auditory icons, and earcons are much more difficult to learn."
- Palladino and Walker [2007]: "spearcons significantly outperform earcons in terms of learning rate."

**Annoyance** (2.2.3): "Long or loud sounds may easily be annoying"; "Users might turn off an annoying sound, even if"
it helps performance (the sentence continues past the page break; paraphrased).

**Fast speech** (2.3.1): "Blind users can comprehend spoken material at a speech rate that is 1.6-2.5 times faster than
sighted users [Asakawa et al. 2003; Moos and Trouvain 2007]." "very fast speech can enhance auditory menu navigation for
many experienced visually impaired users, but for those who are not familiar with it (including most sighted users),
fast speech is not sufficient (or even useful) by itself."

**Spindex** (2.3.2): "the cue is based on the pronunciation of the first letter of each menu item. For instance, the
spindex cue for "Apple" would be a sound based on the spoken sound "A."" It serves rough navigation in long sorted
lists: "users pass over the nontarget alphabet groups by glancing at the initials." "truncated speech sounds are complex
and are not consistent, and thus do not allow users to make sure where they are in the list."

**Visually impaired participants (Experiment 3)** (5.3): "visually impaired participants demonstrated better performance
in the TTS + spindex condition than in the TTS-only condition", and rated it higher. Of their preferences, in the same experiment: "No one
preferred the TTS alone." One participant: "Spindex was nice to hear letters pronounced, but difficult and slow to
process letters and names."

## 2. Jeon et al. 2009 (full text)

24 undergraduates searched an alphabetised list of 150 song titles while playing a ball-catching game; five conditions:
no sound, TTS only, spearcon + TTS, spindex + TTS, spindex + spearcon + TTS.

- **How spearcons were made:** "a MATLAB script that compresses each TTS cue logarithmically while maintaining original
  sound frequency. Logarithmic compression is currently considered the preferred compression technique for creating
  spearcons, because it compresses longer phrases more than shorter phrases. Shorter words tend to sound more like
  "clicks" if they are compressed too much". Spearcons "were prepended to each TTS menu item, with a 250 ms silent
  interval". The compression ratio itself is not given.
- **Spindex:** the "attenuated" version, cues "attenuated by -20 dB from the first menu item in a letter category".
- **Search time** (ms): TTS-only M = 28195.23; spindex + TTS M = 28607.71; spindex + spearcon + TTS M = 30871.16; no sound
  M = 35412.12. Only TTS-only and spindex + TTS were significantly faster than no sound. "the spearcon + TTS and mixed
  cue conditions only showed marginally faster performance than the no sound condition".
- **Workload** (NASA TLX): every audio condition was lower than no sound; "the spindex + TTS, t(23) = 2.294, p = .031 and
  the spindex + spearcon + TTS, t(23) = 1.933, p = .066 showed marginally lower perceived workload than TTS-only."
- **Preference:** "participants clearly preferred the spindex + TTS (N = 10) and the spindex + spearcon + TTS (N = 10) to
  others (the no sound, N = 1; TTSonly, N = 2; the spearcon + TTS, N = 1)".
- Search times fell from block 1 to block 2: practice helps.

## 3. Walker et al. 2013 (record only)

Objective, exact: "The goal of this project is to evaluate a new auditory cue, which the authors call spearcons". The
rest, paraphrased by the fetch tool: across five experiments, spearcons beat traditional and hybrid auditory cues on
navigation efficiency, accuracy and learning rate, and beat speech-only cues in two-dimensional menus. Participant
groups, compression method and effect sizes were not read.

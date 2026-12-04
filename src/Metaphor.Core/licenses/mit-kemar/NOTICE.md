# MIT KEMAR HRTF measurements

The mod's 3D audio (`field.hrtf`) filters its sounds with data derived from the MIT KEMAR HRTF measurements:

> This data is Copyright 1994 by the MIT Media Laboratory. It is provided free with no restrictions on use, provided
> the authors are cited when the data is used in any research or commercial application.

Authors: Bill Gardner and Keith Martin, MIT Media Lab Machine Listening Group, "HRTF Measurements of a KEMAR
Dummy-Head Microphone" (MIT Media Lab Perceptual Computing Technical Report #280, 1994; Journal of the Acoustical
Society of America, 1995, doi:10.1121/1.412407).

- **Source:** the diffuse-field equalized set, `https://sound.media.mit.edu/resources/KEMAR/diffuse.zip`, SHA-256
  `a48e73137390626ef1e45d1de6a4d98530c6aa570e71b40f7c4442241ed5fa22`, fetched 2026-12-04.
- **Changes:** each 128-point response was made minimum phase, its interaural delay taken out as a separate number, and
  every filter scaled by one factor, by the mod's generator `tools/Metaphor.HrtfData` (GPL-3.0). The result is built
  into `Metaphor.Core.dll`.

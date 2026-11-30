- **Wall tones are heard with Distance tiers off.** The steady hum was too quiet to hear: `field.wallVolume` now
  defaults to 90 (was 50), and a wall's loudness falls in a straight line over the range instead of dropping off
  near the wall. Distance tiers' wall pings grow louder with the new default too (#1155). `[NEEDS VERIFICATION by ear]`

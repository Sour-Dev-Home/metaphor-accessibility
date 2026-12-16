# When Steam Cloud syncs a game's saves (#2055)

- **Source:** Valve's Steamworks documentation, "Steam Cloud", `https://partner.steamgames.com/doc/features/cloud`; the
  Steam store's data for the game, `https://store.steampowered.com/api/appdetails?appids=2679460`; and a web search
  result quoting Steam Support's "Steam Cloud" page
  (`https://help.steampowered.com/faqs/view/68D2-35AB-09A9-7678`), whose own text didn't load when fetched.
- **Saved:** 2026-12-16.
- **Game build:** none; the store page names no build.

## The game uses Steam Cloud

The store data for app 2679460, Metaphor: ReFantazio, lists the category "Steam Cloud" (id 23). Which files it syncs,
and whether through Auto-Cloud or the Cloud API, isn't said.

## What Valve says

From the Steamworks page:

- Files "will automatically be replicated to the Steam servers after the game exits".
- Auto-Cloud: "Steam will automatically sync the groups of files when the application launches and exits."
- "Any matching files which change during the session will be uploaded to Cloud storage immediately afterward."
- "If the user changes computers, the files are automatically downloaded to the new computer prior to the game
  launching."
- "Users can also disable the Cloud synchronization on a per-game basis in each game's properties."

From Steam Support's page, as the search result gave it: the conflict window "will be shown when a game is launched, if
Steam detects that the local files associated with that game differ from the ones stored on the cloud". This second-hand
text is `[NEEDS VERIFICATION]` against the page itself.

## What isn't said

Neither says what Steam does with a save folder put back by hand while Cloud was off for the game, nor which copy a
conflict window recommends: `[NEEDS VERIFICATION]` on this game.

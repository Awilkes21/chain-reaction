# Playtesting Chain Reaction

## First launch

Extract the Windows ZIP and run **ChainReaction.exe**. No account or installation is required. The game and the editor share one local profile. Starting another run replaces the active run. The [recovery guide](Release.md) explains what is kept.

**T** opens Practice Circuit. Follow the illuminated controls, or press Esc to leave. The lesson uses a temporary version of Standard seed 15. Your real machine, undo history, shot recordings and saved run stay intact. You can repeat the lesson at any time.

![Practice circuit showing the Dynamo placement step](Practice.png)

**Enter** starts the displayed game or resumes it. **N** sets the difficulty or seed. During play, Esc cancels an action or opens the menu. **O** on the menu opens settings. Master volume includes interface sounds. Machine effects controls reactions and scoring. M toggles mute. F11 switches between windowed and fullscreen. Reduced motion skips live shot animations and disables shake. Voluntary replays still animate. Game zoom ranges from 100% to 150%. Move the pointer near an edge to pan. The main menu and practice always fit the window.

## Online sharing

Sharing is optional and starts off. On a configured desktop build press **D** and select **Online Sharing**. Check the receiving address and choose **Share New Runs**. Start a new run. The game sends updated snapshots automatically, including unfinished attempts. It queues them when offline. Practice, earlier history and diagnostics stay private.

Return to this screen to stop, check upload status or delete previously shared attempts. Stopping clears unsent work. Only deletion removes previously received runs. Retain the profile until the server confirms deletion. A random ID links your attempts. The server records receipt time and retains each run for 90 days after its latest update. See [collector controls and limitations](Telemetry.md#data-and-control).

## Local recording

1. Open **Playtest Data** from the menu with **D**. Choose **Record Runs Locally** before starting a new run. Recording starts off. You can play without enabling it.
2. Play as usual. Closing and continuing the same saved shift keeps the attempt together when its history still matches. Explicitly starting over while recording marks the previous unfinished attempt abandoned. Practice is excluded.
3. From the menu or results screen choose **Playtest Data → Export JSON → Open Folder**. Review the export before sharing it. One export includes the available history. Send only your latest file to the person running the test.
4. **Stop Local Recording** keeps past entries. **Clear History** asks for confirmation and removes the local history. It keeps the current game, recording preference, online sharing settings and exported copies.

The game stores at most 20 recent attempts, subject to a total 4 MiB limit. Each includes the build, seed, difficulty, outcome, attempts at each quota, selected cells, links, machine snapshots, activations, energy, output, cash, deck size, purchases, rerolls, deck changes, route choices and coarse decision times. Decisions are settled actions. Layout snapshots show the board at firing time. A run with over 512 logged decisions is flagged as partial.

Local recording excludes names, account details, device identifiers, raw input events and wall-clock timestamps. Files use a timestamp in their **filename**, which you can rename. Active seconds exclude playback, the main menu and loss of window focus. The timer stops after a minute without input and caps each interval at an hour. Time spent reading choices is included. These values approximate decision time. Recording and export work offline. The game never uploads the local history file.

**Export Diagnostics** creates a separate technical report. For bugs, include the build, what you did, what you expected and a screenshot if helpful. Review the [diagnostic fields](Release.md#save-recovery) before sharing.

## Reviewing results

Open [Lab → Playtests](LabDesk.md#playtests) and choose **Load online** for a configured collector or **Import JSON** for the latest file from each participant. Lab accepts up to ten files in one import. It compares each eligible win or loss to one bot on the same seed and difficulty. The client lists exclusions separately. Unfinished, abandoned, partial, older-build and legacy-rule attempts contribute to the activity view. They do not count as paired wins or losses. The file format checks structure and bounds. Local edits can still affect reported results.

Treat retries as repeated attempts. Use **Hide retries** or compare within one difficulty before drawing conclusions. Seed and difficulty match the initial conditions. Decisions can lead to different routes and later offers. Players and bots may have very different access to parts and strategies. Local imports have no automatic participant identification or cross-file deduplication.

## First playtest priorities

| Priority | What to observe |
| --- | --- |
| P0 | Can a new player fire, change the preview and recognize a dry socket without outside coaching? Note whether they try practice first. |
| P0 | Can a tester launch the unpacked build, quit in a shop, continue, recover from a failure and find their export? Check volume and motion on their hardware. |
| P1 | Can they explain the projected score, their first missed quota, the benefit of a link and the difference between two jobs? |
| P1 | Compare actual purchases and deck edits with each bot on matching starts. Look for repeated confusion before changing balance. |
| P2 | Evaluate keyboard-only construction, remapping, translated layouts and longer-term experiment history after observing the first group. |

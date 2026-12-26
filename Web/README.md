# Chain Reaction in the browser

Three independent challenges from Standard seed 9. Reach each quota in three shots or fewer. Try to beat your own shot count. First Light teaches the basic chain, Overload rewards splitting into Relay, and Brownout asks you to manage a smaller starting budget. Each challenge starts at a fixed checkpoint, so you can retry any of them without replaying a shop. The desktop game includes the full route, deck building and nine-round run.

## Local play

Install the .NET 10 SDK and Node.js 20 or newer. Run these commands from the repository root. Allow NuGet access for the first build.

```sh
cd Web
npm run dev
```

Open [127.0.0.1:39709](http://127.0.0.1:39709/). Set the PORT environment variable to use a different port. Dev mode publishes the C# code in Release, then serves the HTML, styles and JS directly from wwwroot. Refresh after editing the UI. Rebuild after changing C#. Stop the server with Ctrl+C. The development server binds only to loopback. No npm install is necessary for playing. The project uses the SDK's prebuilt browser runtime, so the optional wasm-tools native relinking workload is unnecessary.

* Pick a cell with a click, tap or 1–5. Matching partners get a Link button. Shift + number also links. R redraws the lead once. A or B switches the inlet.
* Drag a module or select it and choose its destination. An occupied destination swaps parts. Select a fitted module and use Cross, or click its output jack. Fork already feeds both tracks. Z undoes layout edits since the last firing.
* Space fires or skips animation. Enter operates focused buttons. P opens the inspector. Show travel includes the full ordered trace. M toggles sound, which starts off. Esc closes a dialog or cancels a selection.
* Hint gives one clue at a time. Solution reveals one working route. Replay resets that challenge and performs the listed moves. Stop leaves the demonstrated position in place. Reloading the page clears progress. The browser never reads desktop saves.

## Build and test

From Web, produce a trimmed release, preview the published assets, or run the checks. Stop an existing server before starting a second one on the same port.

```sh
npm run build
npm start
```

The build command runs `dotnet publish Console.csproj -c Release`. Only **bin/Release/net10.0/publish/wwwroot/** is the website. The UI has no framework or third-party production scripts. Static hosting needs neither Node nor a .NET server. A file:// URL will not work.

```sh
npm ci
npm run build
npm test
```

Browser checks use a locally installed Chrome with Playwright Core. Set CHANNEL to msedge for an installed Microsoft Edge. The test server uses an ephemeral local port. For native-only checks run `dotnet run --project Verify -c Release` from Web. Run `dotnet test Tests -c Release` from the repository root for the desktop suite. The web targets stay outside the Godot solution and editor import tree.

[Verify/Program.cs](Verify/Program.cs) drives both a native Run and the browser command adapter. It checks the settled state, preview, ordered events, undo history, rejected commands, known hand calculations and replay cues. It generates ignored artifacts/parity.json. [check.mjs](check.mjs) sends the same commands to a separate instance of the published WebAssembly module, compares complete responses, then plays the actual UI. Screenshots land under artifacts/. The browser suite reports transfer sizes from Resource Timing, navigation to circuit-ready, a cached reload, frame intervals during one shot and the cost of 1,000 previews including JSON and interop. Its throttled phone profile applies 4× CPU slowdown, 80 ms latency and 10 Mbps download in desktop Chrome. It does not measure real mobile hardware.

## Where the rules live

[Godot's web export guidance](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_web.html) describes the C# limitation. This project uses [standalone .NET browser interop](https://learn.microsoft.com/en-us/aspnet/core/client-side/dotnet-interop/wasm-browser-app?view=aspnetcore-10.0) to run the original [Circuit library](../Logic) locally.

* [Session.cs](Session.cs) owns the Run and cell selection. Start reaches later checkpoints with real firings, purchases and route choices. Act validates a command, calls Run and returns a source-generated JSON frame. Fit previews a proposed swap without touching history. Solution supplies ordinary commands. After a rule or shop change, rerun the fixture checks before changing expected results.
* [Program.cs](Program.cs) exports those three calls to JavaScript. [game.js](wwwroot/game.js) handles pointers, focus, keys, dialogs, challenges and the shot ledger. It uses native ES modules so a .NET publish can build the site without a separate frontend compiler. A TypeScript client could use the same contract. Blazor would add a second component lifecycle for a small UI that already needs direct SVG geometry and pointer handling.
* [instruments.js](wwwroot/instruments.js) draws active routes from Travel events. Pulses grouped by column share paths. The inspector retains individual event order and per-output points. The scope is a visualization of relative amplitudes. Animated playback consumes a committed result. Skipping has no effect on the score. Reduced motion skips travel automatically.

## Hosting and portfolio integration

Use a fresh build directory in CI. A clean checkout avoids accumulating older fingerprinted assets. For example, run this from the repository root with .NET 10 available.

```sh
dotnet publish Web/Console.csproj -c Release -o dist/browser
```

1. Publish the **contents of dist/browser/wwwroot** as a static site, including _framework. Cloudflare Pages direct upload or a static VPS is sufficient. For Vercel or Pages without a .NET SDK, build outside the provider and supply the prebuilt directory. No functions, login, database, rewrite for client routing or special isolation headers are needed.
2. Serve HTTPS, JS modules as JavaScript and .wasm as application/wasm. Enable Brotli or gzip. If using precompressed sidecars, serve them at the original URL with the matching Content-Encoding, original MIME type and Vary: Accept-Encoding. Never redirect missing assets to index.html.
3. Revalidate the root HTML, CSS, JS and _framework/dotnet.js. Use long-lived immutable caching only for content-fingerprinted files such as _framework/Circuit.<hash>.wasm. Replace the release as a unit. Check a cold load, a reload, and the 66-point example in the hosted build.
4. The intended address is https://chainreaction.awilkes.dev. After the site is live, add a **Play in browser** link to the Chain Reaction project at awilkes.dev next to the video and Windows download. A direct link preserves the full game area on phones and keeps the WebAssembly download off the portfolio landing page.
5. The Windows link currently opens the repository's build instructions. Once the portfolio serves its ZIP, update the third navigation anchor in wwwroot/index.html to `https://awilkes.dev/projects/chain-reaction/ChainReaction-win-x64.zip` and label it **Windows game ↓**. Verify the actual ZIP response before switching. Keep the executable separate from the demo payload.

No hosting or DNS changes are performed by these scripts.

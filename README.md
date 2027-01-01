# VanaChatBridge Sample

**Windows reference sender 0.3.4.1 · VCB2 · MIT**

A small desktop reference application for preparing a short English message outside the game and requesting one explicit in-game chat confirmation using a separate compatible VanaCore addon (not provided here). It is useful as a starting point for accessibility and communication tools. The Sample has no translation API, account, HTTP client, telemetry, network connection to the game, or input synthesis. It uses only a selected local mailbox folder.

**Important:** The native VanaChatBridge addon, version 0.3.4, is not included in this repository. This project does not constitute approval to use the addon on any server. The addon is a proposed T1 attended chat helper. On 2027-01-01, version 0.3.4 was published on FFXIPS and a Trusted review was requested. It is pending review; neither Trusted status nor CatsEyeXI usage approval has been confirmed. Do not use it on CatsEyeXI before approval of the actual addon and usage scope. An offline mock is available without the addon or a game.

## Try the Sample offline

1. Download the [Windows x64 Sample 0.3.4.1 preview](https://github.com/vizgaruv/VanaChatBridge-Sample/releases/tag/v0.3.4.1) and extract it to a new local folder.
2. Run Sample.exe (self-contained .NET, no installation needed).
3. Select **Offline mock**, choose PT, LS1 or LS2, enter a short ASCII line such as "Hello, this is a test.", and press **Request confirmation**.
4. Press **Confirm mock**. The result is **Simulated**. Nothing is sent to a game or outside service.

## Isolated test-server connection

Use the separate addon only in a test environment you own/control, or in an approved server environment within the approved usage scope.

1. In the test client, open the addon settings using `/vcb` and use **Copy mailbox path**. The native addon is not provided here.
2. Paste the mailbox path and enter the exact local test character name in Sample, then select **Pair SIM**.
3. Compare the short code in both screens and confirm in the game. Only one local producer is permitted per character mailbox.
4. Select a valid PT / LS1 / LS2 membership, enter a new ASCII line, and request confirmation. The exact destination/message appears in the game. Confirm it there. The Sample reports `simulated` in SIM mode.
5. A zone transition suspends the session, invalidates any pending request and old snapshot (text may remain in the editor and is not resent), and may recover for the same authenticated login. If the session cannot safely resume, pair explicitly again. Cancel and expiry are supported. Stop and unpair when finished. The optional LIVE mode is not proof of server approval.

## Constraints and limitations

- PT, LS1, LS2 only, at most 100 printable ASCII bytes, no leading/trailing spaces, leading slash, or command-injection delimiters. A consecutive duplicate of the same channel and text is rejected. A canceled/timed-out accepted request can still be the previous request. The Sample UI also retains its last request in the current window; it does not retry automatically.
- One explicitly paired session, 30-second pairing/request limits, no automatic sends, arbitrary commands, game-memory access, or network calls by the Sample. The separate receiver controls actual confirmation and sending; local labels do not authenticate a program.
- Client-side acknowledgement does not prove server delivery. Unknown results must not be automatically retried. The protocol is a local cooperative interface, not defense against arbitrary hostile programs running as the same OS user.
- The native receiver's observed combat-HUD path is mouse-only, subject to menu/typing/focus, panel visibility, destination and session checks. VanaCore 0.9.115 does not guarantee exclusive UI mouse capture or distinguish every internal state. Consult the actual addon review materials and staff's approval conditions for its use; the receiver is not distributed here.
- The Sample implementation is Windows x64. Producer-only tests are included and use synthetic temp mailboxes, not a game or a native receiver.
- Any previous successful native addon tests were on a local isolated LandSandBoat environment, not on CatsEyeXI. This Windows Sample executable was cross-built from this public-only source, with private build metadata excluded. The offline synthetic contract tests exercised the producer source in a separate test program, not the Sample.exe WPF UI. The rebuilt public Sample was subsequently tested on Windows with the isolated local server in simulation mode: offline mock, pairing, in-game confirmation with simulated acknowledgement and suspension during zoning were confirmed. Return to ready after zoning was reported by the tester. Live sending with the rebuilt public Sample has not been tested.

## Build and protocol

See [Build and producer tests](docs/build/BUILD-SAMPLE.md) and [VCB2 protocol](docs/PROTOCOL-2.md). The source for the reference producer is in Sample/ and Shared/. This repository intentionally includes no native add-on Lua or actual receiver implementation, no private translation application, no real logs, no credentials, no screenshots with user data, and no private Git history.

## License

The Sample source, synthetic producer tests and public protocol documentation in this repository are [MIT licensed](LICENSE). The separate native addon (not provided here) and any private applications are **not** licensed or distributed by this repository. The self-contained binary contains third-party .NET runtime components; see the accompanying NOTICES/ files. The MIT license grants no permission to violate server rules or bypass approval. See [CatsEyeXI addon policy](https://new.catseyexi.com/addon-policy).

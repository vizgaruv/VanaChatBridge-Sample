# VanaChatBridge VCB2 — local reference producer protocol

Scope: Windows Sample 0.3.4.1, separate compatible native receiver 0.3.4 (not provided here). Do not use an unapproved native receiver on CatsEyeXI. This document describes interoperability; it does not include the receiver, expose any real tokens, or authorize automatic confirmation. VCB1 intentionally incompatible.

## Transport and identity

The selected local fixed-drive folder ends in vcb-mailbox under the exact character's folder. File names have the vcb- prefix; records are printable ASCII delimited by vertical bars, no newlines. Use canonical positive decimal numbers (IDs/epoch/sequence in 1..2147483647) and Unix wall-clock seconds. Producer should operate one UI thread per instance, keep the owner lock file exclusively opened, reject symlinks/reparse points, non-local paths, and unsafe file types, and publish producer records by atomic rename from a temporary same-directory file. Never write receiver-owned marker, ready, pause or ack on actual use. Records are short, at most 512 bytes; the request itself may not exceed 420 bytes. No network communication, no input synthesis.

| File | Writer | Record format |
| --- | --- | --- |
| vcb-marker | Receiver | VANA-CHAT-BRIDGE/2\|Name |
| vcb-pair | Producer | P1 or P2\|token\|label\|time\|Name (P1 SIM, P2 LIVE) |
| vcb-pulse | Producer | H1\|token\|time |
| vcb-ready | Receiver | V2\|tag\|Name\|id\|zone\|PT\|LS1\|LS2\|time\|mode\|epoch |
| vcb-pause | Receiver | Z2\|tag\|Name\|id\|new epoch\|start wall time\|mode |
| vcb-req | Producer | R2\|token\|seq\|time\|Name\|id\|zone\|channel\|destination\|epoch\|body |
| vcb-cancel | Producer | C1\|token\|seq |
| vcb-ack | Receiver | A1\|tag\|seq\|result |

The token is generated randomly for an explicit producer session (32 bytes encoded in lower-case hex, 64 characters). The tag is the first 16 hex characters; the on-screen comparison code is the last 8. The producer's label is Sample or LsTranslate, a compatibility label only, not authentication of an application. Use Sample for a standalone reference producer. Treat the token and mailbox as private local state. Pairing requires explicit in-game user acceptance; a valid ready must have the matching tag, identity, mode and current session. SIM/LIVE UI mode strings are the literal ASCII wire values `dry`/`live` in both ready and pause records; never enable LIVE on an unapproved server. Heartbeats normally update every 500ms, freshness under 4 seconds, and pairing expires at 30 seconds. Receiving a prior producer's stale tag cannot authorize a new pairing.

PT is the positive leader ID followed by the active member IDs in actual party slot order, separated by dots, or "-" when unavailable. LS1/LS2 are a positive ID or "-". Inspect ready, not a guessed destination; request only PT, LS1 or LS2 and the exact current destination. The receiver decides whether the character is eligible to confirm.

## Request lifecycle

Body: 1–100 printable ASCII bytes, no leading space or slash, trailing space, semicolon, backslash, angle brackets or vertical bar. A consecutive same channel+body accepted request is rejected in a session, including after cancellation or expiry. Do not attempt bypasses. One pending request at a time; use an increasing positive seq. Request expires within 30 seconds. A fresh user action is mandatory for each in-game confirmation. Never auto-retry, auto-confirm, automatically send on input or resubmit stale text; unknown outcomes must be surfaced to the user, not assumed.

Receiver result: simulated, client, cancelled, expired, changed, disconnected, rejected, uncertain or stopped. The client result signifies only a local request to the game client; it is not confirmation of server delivery or another character receiving a message. Simulated does not call the send API. Unexpected/malformed state is a failed request or revoked session.

## Zone transition and producer snapshots

A paired receiver publishes pause before withdrawing old ready, invalidates any pending confirmation, and advances epoch from 1 for each explicit transition, including returning to the same zone. Sending is disabled during suspension. A validated same-login/session transition may recover after stable arrival, bounded by the original 120-second budget. New ready is published before pause is removed. If both records disappear after an already validated pause, tolerate a narrowly bounded 2-second observation race; otherwise fail closed. An unobserved transition can only advance by one epoch and within 120 seconds of the last validated heartbeat observation; invalid present records are not absent. Acknowledgements and current connection state remain separate. Never automatically re-pair or resend.

Sample 0.3.4.1 locally binds snapshots to session tag, per-channel observed destination generation, character ID, zone, epoch and mode; an observed move from destination A to B back to A must still retire old drafts. A party slot order change counts as a changed destination, rather than an invalid numeric sort. Reads are not atomic and validation covers actually observed records; the native receiver independently checks current context before sending. Extra snapshot binding fields are producer-local only and never alter the above wire format. Snapshot observations do not extend heartbeat deadlines. An initial pause observed after expiry of the heartbeat budget invalidates pairing regardless of overlap with ready. An already valid observed pause uses its original absolute deadline.

A user leaving, logging out, unloading the addon, changing character/mode or encountering a stale or malformed session must stop or explicitly pair again when eligible. No automatic authorization. The separate native addon 0.3.4 enforces its own send safeguards and in-game confirmation independently of this producer. It is not part of this repository.

The Sample lacks any game command/packet/memory API. The separate native receiver has UI safety constraints; in VanaCore 0.9.115 full click exclusivity and every internal menu state cannot be guaranteed. Follow staff-approved restrictions.

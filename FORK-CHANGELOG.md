# Fork changelog

Changes in this fork, by agent image version, newest first. For what the fork adds overall, see
[FORK.md](FORK.md).

- **Version numbers:** image versions (`mtconnect-agent-spb:<version>`) are this fork's own. The
  assemblies inside report upstream's version (for example `7.2.0-prerelease`).
- **Commits:** each section names the commit its image was built from, so
  `git log <older>..<newer>` lists everything between two images.
- **Keeping it current:** add to **Unreleased** with each fork commit. When an image is built, turn
  Unreleased into that version's section, with the date and the commit (see
  [deploy/README.md](deploy/README.md), Phase 1).

## Unreleased

Nothing yet.

## 1.4.1 (9 Nov 2026)

Built from `02773e31` on `update/upstream-2026-11`: 1.4.0's agent code, with image changes only.
Reports `7.2.0-prerelease`.

### Changed
- **Non-root:** the image runs as the base image's non-root `app` user (UID 1654). Every image up to
  1.4.0 ran as root.
  - Only `/app` (for `agent.information.json`), `buffer/`, `logs/` and `state/` are writable.
  - The program files stay root-owned.
- **Healthcheck:** upstream's `docker-healthcheck.sh` is now the image's healthcheck. It requests
  `/probe` on port 5000, or `MTCONNECT_HEALTHCHECK_PORT`.
- **Alpine fixes:** the build runs `apk upgrade`, so Alpine fixes land before the base image is
  refreshed (zlib, CVE-2026-4738).

### Upgrade notes
- Host folders mounted for `buffer/`, `logs/` and `state/` must be writable by UID 1654.

## 1.4.0 (6 Nov 2026)

Built from `78c641b0`: `fork/main` plus TrakHound master as of 28 Oct 2026. Reports
`7.2.0-prerelease`.

### From upstream (71 commits since the 28 Sep merge)
- **SHDR line splits:** the SHDR client reassembles lines split across TCP reads and parses them
  correctly. In testing, 1.2.0 lost the values on 50 of 50 split lines; this build lost none.
- **Other upstream changes:** value-based change detection, buffer and broker fixes, the
  event-driven MQTT relay, and new Fanuc, Haas, Tormach and Web UI modules.

### Merge decisions
- **SHDR condition level:** upstream's case-insensitive `TryParse` replaces the fork's own fix.
- **MQTT entity topics:** the fork's per-observation Device UUID is kept, now fed into upstream's
  topic cache.

### Checked
- Probe output lists the same data item ids as 1.2.0 for the production device files.

### Known behaviour
- **Reconnects re-send everything:** `mqtt-relay` (Entity mode, durable relay) re-sends every
  current value, with its original timestamp and sequence, on every connect. Upstream does the same.
  Consumers should de-duplicate on device, data item, timestamp and sequence.

## 1.3.0 (23 Oct 2026)

Built from `c6c8149a`, the merge of TrakHound master up to 28 Sep into `fork/main`. Reports
`7.2.0-prerelease`. That commit is matched by time and content: committed at 16:26 that day, image
saved at 16:45, and it contains both August fixes below.

### Fixed
- **Malformed Device file** (`2d7f4cd2`): a malformed Device file no longer hangs agent startup.
  - The XML reader lets `XmlException` through instead of re-entering the bad node forever.
  - Each Device file is loaded on its own, so one bad file doesn't stop the rest.
  - Unreadable files are logged by name.

### Docs
- The starter-kit config documents the agent-wide settings (`e5a4760b`).

## 1.2.0 (3 Aug 2026)

Built from `6020a210` on `fork/main`. Reports `7.0.0-prerelease`. Confirmed from the image: it
contains the 3 Aug duplicate-Id warning, but not the 4 Aug fix.

This covers everything the fork had added by then (commits from 7 May). Images before 1.2.0 aren't
recorded separately.

### Added
- **Sparkplug B relay module:**
  - The fork now owns the payload contract, topic construction, sequence counters and session
    lifecycle; SparkplugNet was dropped.
  - TLS and mTLS.
  - Conformant birth ordering and NCMD rebirth; DCMD subscription.
  - A bdSeq that survives restarts, with its own file per Edge Node.
  - Condition levels and set-valued observations; real timestamps in DBIRTH.
  - An alarm on dropped observations instead of silent shedding.
- **OPC UA adapter module and library:**
  - Server authentication and policy check; hardened reconnect.
  - Correct source timestamps across reconnects; stale nodes surfaced.
  - A per-adapter `ignoreTimestamps` override.
  - The `opcua-profile-gui` developer tool.
- **Haas Ethernet module and library:**
  - YAML-driven Q-code and macro polling.
  - All items go UNAVAILABLE on a transport outage.
  - Conditions are published as fault states.
  - The macro pass is skipped when a poll aborts.
- **Deployment:** `deploy/` tooling and starter kit, broker TLS and auth examples, documented time
  bases, and the Dockerfile for the custom agent build (.NET 10 SDK build stage).
- **Fork documentation:** `FORK.md`, module docs and docs-site sections.

### Fixed in upstream code
- **SHDR:** condition levels are parsed case-insensitively, so a lower-case level is no longer
  dropped silently.
- **`mqtt-relay`:** TLS is decoupled from client authentication.
- **Shutdown:** SIGTERM now runs the agent's shutdown path, so Sparkplug NDEATH and the relay's
  last will report a planned stop, not a crash.
- **DataItem lookup:** DataItems are resolved per Device, not by DataItem id alone. Ids declared by
  more than one Device file are warned about at startup.

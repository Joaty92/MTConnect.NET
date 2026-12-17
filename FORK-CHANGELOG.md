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

## 1.5.2 (17 Dec 2026)

Built from `5d4493ab` on `feat/relay-topic-by-name`: 1.5.1 plus observation topics by DataItem
name. Runs on .NET 10.0.16 and Alpine 3.25.1. Still reports `7.2.0-prerelease`.

### Added
- **`mqtt-relay` can publish observations under DataItem names: `observationTopicKey: Name`.**
  With `topicStructure: Entity`, the last topic level becomes the DataItem's `name` instead of its
  Id, so `<prefix>/Devices/+/Observations/avail` selects the same signal on every machine. A
  DataItem keeps its Id when it has no name, when its name cannot be a topic level (`/`, `+`,
  `#`), or when its name would give it the same topic as another DataItem of the same Device. In
  that last case every DataItem involved keeps its Id, and the relay logs one warning per clash
  for each Device model (at Debug for the Agent's own Device, whose adapter items repeat names by
  design). The payload is unchanged and still carries `dataItemId`. The default, `Id`, publishes
  exactly as before.

### Tests
- MqttRelay suite: 87 pass (73 + 14 new cases for the topic levels). The embedded agent builds with
  0 warnings; the MQTT library and the relay module build in Release for every target with only the
  existing NuGet target-support warnings.
- The image was built from a `git archive` export with LF line endings. A build from a Windows
  working tree with `core.autocrlf=true` gives the health-check script a CRLF shebang, and the
  container never turns healthy.
- Broker test: Mosquitto 2.1.2 on an isolated test network, two Devices fed by SHDR, Entity / JSON,
  `observationTopicKey: Name`:
  - healthy 5.9 s after start; runs as UID 1654; logs that topics use DataItem names;
  - named DataItems publish under their names, and `<prefix>/Devices/+/Observations/avail` gets
    both Devices although their Ids differ; payloads still carry `dataItemId`;
  - a DataItem without a name keeps its Id; two DataItems with the same name on different paths
    of one Device both keep their Ids, with one warning at startup; the Agent's own clashes log at Debug;
  - SHDR keys still match by name and by Id;
  - `docker stop`: UNAVAILABLE, exit code 0 after 0.8 s; start again: healthy after about 5 s, and
    AVAILABLE when the adapter reconnects;
  - without the key: every topic under its Id, as in 1.5.1, and no new log lines.
- Not exercised: the Sparkplug B relay (unchanged since 1.5.1).

### Upgrade notes
- Nothing changes until `observationTopicKey: Name` is set in the `mqtt-relay` module (Entity
  topics only).
- Once it is set, every named DataItem moves to a new topic. Subscribers and broker rules that
  match the last topic level must move with it.
- A Condition that returns to normal is published as an empty array (`[]`) with no `dataItemId`
  in it. A broker rule that records those takes the DataItem from the topic, so with `Name` it
  gets the name and must map it back to the Id (from the Device model) before the switch, or each
  clear is stored under a different key from its fault and the fault never reads as cleared.
- Retained messages on the old Id topics stay on the broker until they are cleared, so a
  subscriber to `Observations/#` sees both sets until then.

## 1.5.1 (13 Dec 2026)

Built from `c990af6d` on `update/upstream-2026-12`: 1.5.0 on an Alpine 3.25 base. Runs on .NET
10.0.16. Still reports `7.2.0-prerelease`.

### Security
- **The image runs on Alpine 3.25** (`runtime:10.0-alpine3.25`). Docker Scout found two high
  vulnerabilities in 1.5.0's Alpine 3.24 base: busybox CVE-2026-140044 (fixed in 1.38.0-r9) and
  musl CVE-2026-107891 (fixed in 1.2.6-r6). Alpine 3.24's repo has neither fix, so `apk upgrade`
  could not pick them up; Microsoft's Alpine 3.25 image has busybox 1.38.0-r9 and musl 1.2.6-r7.
  The floating `10.0-alpine` tag was still Alpine 3.24, so the Dockerfile names 3.25.
- ICU is unchanged apart from its patch release: the same English-only data package
  (`icu-data-en`) as 1.5.0, 78.1 → 78.3.

### Tests
- Docker Scout: 0 vulnerabilities at any severity (1.5.0: 2 high). Trivy: 0 vulnerabilities and 0
  secrets.
- The same broker test as 1.5.0, with the same results: healthy 5.5 s after start, UID 1654;
  AVAILABLE 4.4 s after start, retained; entity observations and Sparkplug B traffic flow;
  `docker stop` gives UNAVAILABLE 0.09 s and NDEATH 0.05 s later, exit code 0; a restart gives
  AVAILABLE and a new NBIRTH; `docker kill` gives the Last Will UNAVAILABLE and NDEATH at once.

## 1.5.0 (11 Dec 2026)

Built from `2139da2b` on `update/upstream-2026-12`. Never deployed: 1.5.1 replaces it. 1.4.3 plus upstream master as of 26 Nov 2026
(`39380ba0`, which includes the `v7.2.0` tag), 39 upstream commits since the 28 Oct merge. Runs on
.NET 10.0.16. Still reports `7.2.0-prerelease`.

### Security
- **.NET 10.0.16**, Microsoft's security release of 8 Dec 2026. 1.4.3 runs .NET 8.0.33, and .NET 8
  gets no more fixes: it went out of support on 10 Nov 2026, and its final patch (8.0.34) was not
  in 1.4.3 either. Of the December fixes, those that can reach this agent are the JSON/CBOR and
  System.Text.Json denial-of-service fixes (CVE-2026-128145, CVE-2026-136570), the Linux TLS
  fixes (CVE-2026-133284, CVE-2026-133301) and the ZIP fix (CVE-2026-133285). The agent has no
  ASP.NET Core, and the QUIC and socket fixes are Windows-only.
- **System.Text.Json 10.0.16** is pinned in the OPC UA library. The OPC UA package (1.5.378.145)
  depends on 10.0.8, which has the same JSON advisories, and NuGet's audit now stops the build on
  it. 1.4.3 ships that 10.0.8 copy and loads it in place of .NET 8's own. 1.5.0 carries no copy
  and uses the runtime's. Remove the pin once the OPC UA package depends on a fixed version.
- Built with SDK 10.0.405, which carries the NuGet client fix (CVE-2026-136567).

### Changed
- **The image runs on .NET 10** (`runtime:10.0-alpine`). .NET 8 went out of support on 10 Nov
  2026, and upstream's own images moved to .NET 10. The embedded agent's project now targets
  `net10.0`, because restore ignores `-f`.
- **Fork module references** in the Applications-Agents project now apply to .NET 6 and later. They
  listed net6.0 to net9.0, so a .NET 10 build would have left out the Sparkplug B, OPC UA and Haas
  Ethernet modules without any error.
- **Central package versions:** the OPC UA and Sparkplug B libraries and the Sparkplug B tests no
  longer set their own versions. The fork-only packages (OPC UA, protobuf-net, SparkplugNet) are in
  a marked block in `Directory.Packages.props`, at the versions they had. MQTTnet was already
  4.3.7.1207 on both sides. The Sparkplug B tests now get their test packages from
  `tests/Directory.Build.props`, at upstream's newer versions.
- **Health-check script** is now the fork's own `deploy/docker-healthcheck.sh`. Upstream removed its
  release builder, where the Dockerfile used to copy it from. The check is unchanged.
- **Docs:** upstream moved its documentation to trakhound.com and deleted the `docs/` site, so the
  fork's sections in `docs/configure/module-config.md` and `docs/README.md` went with it. Each fork
  module's ReadMe covers the same settings. FORK.md updated to match, including the sync steps.

### From upstream
- NLog's default configs write to a `logs/` folder on Linux (they used Windows `logs\` paths). The
  starter kit's NLog.config already used `/app/logs/`, so deployed agents are unaffected.
- Built-in modules, the Python processor and the formatters are registered at startup as well as
  found by the DLL scan, which still runs, so the fork's modules load as before.
- Package versions are managed centrally (`Directory.Packages.props`).
- Web UI: restyled, agent name in the tab title, favicon.
- Fixes in parts the fork does not use: the adapter MQTT module's empty payloads,
  `Device.RemoveDataItem` for DataItems on the Device, packaged default configs.

### Kept
- **The fork's `mqtt-relay` TLS code**, over upstream's fix in `6179da3a`. Upstream now honours
  `useTls` on its own and no longer lets credentials replace the TLS options, but a `tls:` block
  with only a CA (no client certificate) is still ignored there: plaintext without `useTls`, or the
  system trust store instead of the pinned CA with it.

### Tests
- Built with the .NET 10 SDK; test suites run on the .NET 10 runtime (roll-forward), on `5b4fd645`
  (the later System.Text.Json pin touches only the OPC UA library). All pass: MqttRelay (73),
  SparkplugB (60), SHDR (74), XML (148), Common (4,315).
- The agent publishes for `net10.0` with all 13 modules, including the three fork modules; the
  Applications-Agents library still builds for all its older targets.
- Smoke run of the published agent: `/probe` answers 200; the MQTT and Sparkplug B relays load and
  retry an absent broker; SIGTERM gives exit code 0; log files land in `logs/`.
- The amd64 image, against a Mosquitto 2.0.20 broker on an isolated test network, with the
  production relay settings (Entity, JSON, durable relay) and the Sparkplug B relay:
  - healthy 6 s after start; runs as UID 1654; `dotnet --list-runtimes` shows 10.0.16 only;
  - AVAILABLE 4.5 s after start, retained; entity observations and Sparkplug NBIRTH, DBIRTH and
    DDATA flow;
  - `docker stop`: UNAVAILABLE 0.10 s and NDEATH 0.07 s later, exit code 0 after 0.23 s;
  - start again: AVAILABLE 3.5 s later, a new NBIRTH, and the durable relay resends what it missed;
  - `docker kill` (no clean stop): the broker's Last Will UNAVAILABLE and NDEATH at once.

## 1.4.3 (13 Nov 2026)

Built from `eda29f34` on `update/upstream-2026-11`: 1.4.2 plus the renamed availability topic.
1.4.2 was never deployed. Reports `7.2.0-prerelease`.

### Changed
- **The agent's availability topic is now `{TopicPrefix}/Agent/{AgentUuid}/Availability`**, renamed
  from `.../Available`. It carries AVAILABLE / UNAVAILABLE, the values of MTConnect's AVAILABILITY
  item, and the old name read like a value. `AvailabilityTopic.AvailableSegment` is now
  `AvailabilitySegment`. Subscribers to `.../Available` must move to `.../Availability`.

### Tests
- MqttRelay suite (73) passes, with the topic tests pinned to `.../Availability`.
- Test bench (the same code), watching `<prefix>/Agent/<agentUuid>/Availability`:
  - `docker stop`: UNAVAILABLE 0.1 s later, exit code 0;
  - start: AVAILABLE 0.8 s after the container starts;
  - `docker kill` (no clean stop): the broker's Last Will, UNAVAILABLE, at once.

### Upgrade notes
- Anything subscribed to `<prefix>/Agent/<agentUuid>/Available` must move to `.../Availability`.
- Coming from 1.4.0 or 1.4.1: 1.4.2's notes apply too (`stop_grace_period: 30s`; UNAVAILABLE for
  every item on each stop; the non-root user from 1.4.1).

## 1.4.2 (13 Nov 2026)

Never deployed: superseded by 1.4.3 the same day. Built from `8416a157` on `update/upstream-2026-11`: 1.4.1 plus a clean stop, and AVAILABLE
on connect in Entity mode. Reports `7.2.0-prerelease`.

### Fixed
- **Stopping the agent now marks everything UNAVAILABLE and gets that out.** This applies to every
  stop: `docker stop` (the image's program calls `StopAgent()` on SIGTERM, since e508f808), Ctrl+C
  and a configuration reload.
  - **Before:** `StopAgent()` disposed the agent before stopping any module. So an adapter that
    disconnected as it stopped could no longer mark its device UNAVAILABLE, and no relay ever sent
    anything about the stop.
  - **Now:**
    1. input modules (adapters) stop first;
    2. every DataItem of every Device (CONDITIONs too) is marked UNAVAILABLE, as an SHDR adapter
       does when its connection drops;
    3. then the output modules stop (relays, servers, brokers), so they still pass that on;
    4. only then is the agent disposed.
  - New: `MTConnectAgentModules.StopInputs()` and `MTConnectAgentModules.IsOutputModule()`, by
    `ConfigurationTypeId`: http-server, mqtt-broker, mqtt-relay, sparkplug-relay and web-ui are
    outputs.
- **MQTT relay stop:**
  - **Before:** `OnStop` cancelled first, which also stopped the publish queue, so anything still
    queued was dropped.
  - **Now:** it sends what the queue holds first, including the batch in flight (up to 5 s, while
    connected), then publishes the agent's UNAVAILABLE and disconnects as before.
- **MQTT relay, Entity mode: says AVAILABLE again on connect.**
  - **Before:** only the Document server's probe handler published the agent's AVAILABLE. So in
    Entity mode the retained `<prefix>/Agent/<agentUuid>/Available` held the UNAVAILABLE from the
    last disconnect (Last Will or clean stop) for as long as the agent then ran.
  - **Now:** after connecting, and after relaying the backlog, devices, current values and assets,
    it publishes AVAILABLE (retained).

### Tests
- `ModuleStopOrderTests` (Common): which module types count as outputs. Common (4,306) and
  MqttRelay (73) suites pass; the agent also compiles for net48.
- Test bench (the same code, fed by the SHDR simulator):
  - `docker stop` sent UNAVAILABLE for every item of all 9 devices (893 items) and the agent's
    own UNAVAILABLE within 0.12 s, exiting with code 0 after 0.4 s.
  - While the agent runs, its retained status is AVAILABLE.

### Upgrade notes
- Give the container time to stop cleanly: `stop_grace_period: 30s` in its compose service.
  Docker's default is 10 s, and the relay can take up to 5 s to send and 5 s to disconnect.
- Expect UNAVAILABLE for every item each time an agent is stopped or restarted.
- Coming from 1.4.0: 1.4.1's notes apply too. The image runs as the non-root user UID 1654, so
  host folders mounted for `buffer/`, `logs/` and `state/` must be writable by it.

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

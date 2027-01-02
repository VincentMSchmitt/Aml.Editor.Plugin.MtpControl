# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.1.2] - 2027-01-02

### Fixed

- When an MTP has no services because its service set does not point to the service hierarchy, the empty panel
  now says so, with the clause of the standard. Before, it only offered to connect.
- An MTP 1.1 file whose service set points to an ID that no hierarchy has, or has a reference without an ID,
  now gets a conformance finding for it (VDI/VDE/NAMUR 2658 Blatt 1 §8.3). MTP 2.0 files already had one.

## [1.1.1] - 2027-01-02

### Fixed

- Connecting to an OPC UA Local Discovery Server instead of the PEA (typically `opc.tcp://localhost:4840`
  with the `UALDS` service running) now fails on the first attempt with a message that names the discovery
  server and, for `localhost`, suggests `127.0.0.1`. Before, it failed after every retry with
  `BadSecureChannelClosed`. **Discover** in Settings → Security reports it too, instead of listing the
  discovery server's policies as if they were the PEA's.

## [1.1.0] - 2026-11-22

MTP 2.0 support next to MTP 1.1: version detection, per-version extraction profiles, and a version flair
with override in the panel.

### Added

- `MtpVersionDetector` (Core): decides whether a document is MTP 1.1 or MTP 2.0 before extraction —
  from the manifest declaration (exact whitelist: `VDI/VDE/NAMUR 2658-1:Manifest` 1.1.0,
  `ModuleTypePackage:Manifest.Base` 2.0.0), inferred from the aspect structure when nothing is declared,
  or forced by the user. Any other declared version or manifest identifier is refused with a reason and
  can never be forced.
- Test fixtures: the paired TIA Portal Bohrmodul export as MTP 1.1 and MTP 2.0 (`TiaBohrmodul_Mtp11`,
  `TiaBohrmodul_Mtp20`, `.aml` and `.mtp`), and four synthetic version-detection fixtures.
- `MtpLoader` (Core): the single entry point that detects the version, picks its profile and extracts.
  The result carries the `MtpVersionInfo` on success and on refusal; `PeaModel` gains `Version`.
- Node-ID kind fallback (`NodeKindResolver`, Core): an OPC UA item's `Identifier` with no derived
  node-ID attribute type, or only the base `OPCUABaseNodeIDType`, now takes its kind from
  `AttributeDataType` (`xs:string` → String, `xs:ID` → Guid, `xs:base64Binary` → Opaque, integer types →
  Numeric), and the file gets one VDI/VDE/NAMUR 2658 Blatt 5.1 Table 33 conformance warning. The TIA
  Portal 1.1 export becomes bindable — before, all of its nodes came out `Unknown` and were rejected.
- `Mtp20Profile` (Core): reads MTP 2.0 files. DataAssemblies and the OPC UA server are found through the
  `DataAssemblySet` / `ServerAssemblySet` aspect references, matching the hierarchy by ID; write permission
  comes from `AccessInfo` in the DataAssembly class library, walking the base-class chain. A variable with
  no `AccessInfo` is read-only and warned about. The TIA Portal 2.0 export extracts in full (1 service,
  1 procedure, 42 service nodes, endpoint). `MtpLoader` now reads 2.0 files instead of refusing them.
- `PeaController` version state (Core): `VersionInfo` (kept on success and on refusal), `ForceVersion(version)`
  to re-read the loaded document as another version or back on automatic (`null`) — refused while a
  connection is live or being made, and on a file that declares an unsupported version — `ForcedVersion`,
  reset to automatic on every load and never persisted, and a `VersionRefused` event raised once per load of
  an MTP whose version is refused, and `IsMtp`, which tells a refused MTP from a document that is no MTP.
- The MTP version flair (panel footer, right): green for a declared supported version, amber for an inferred
  or forced one, red for a refused one, with the full declaration in its tooltip. Clicking it offers
  *Auto (detected: …)* / *Force MTP 1.1* / *Force MTP 2.0*; the menu is locked while connected and absent
  for a file that declares an unsupported version. Label, tone and menu state come from
  `MtpVersionFlairProjection` in Core. New `Caution.*` amber brushes (6.09 light / 7.15 dark).
- An information box, *MTP version not supported*, when a file explicitly opened with **Open MTP file** is
  refused for its version — once per open. A refused version no longer fills the red error line; the flair
  and the box explain it, and the empty-panel text says what to do.
- MTP 2.0 conformance findings, each citing its clause of the V2.0.0 release: a broken `ServiceSet` /
  `DataAssemblySet` / `ServerAssemblySet` link (Part 1 §11.2); elements declared against an MTP 1.1
  library — `MTPDataObjectSUCLib` (Part 3 §8.6.2), `MTPCommunicationSUCLib` (Part 5 §8.4.2),
  `MTPCommunicationICLib` (Part 5 §8.4.6); a wrong procedure class (Part 4 §8.5.7 Table 21); an untyped
  ID link (Part 1 §11.3); an `Identifier` without a derived node-ID type (Part 5-1 §8.10.2 Table 6). The
  VDI 2658 rules no longer run against a file read as 2.0.

### Changed

- Extraction reads through a per-version `MtpProfile` (`Core/Mtp/Profiles/`): `MtpModelExtractor.Extract`,
  `EndpointResolver.Resolve` and `ConformanceChecker.Check` now take the profile, and `Mtp11Profile` holds
  the existing MTP 1.1 class paths and steps unchanged. No behaviour change for 1.1 files.
- An explicit node-ID attribute type is matched on its last path segment, so the MTP 2.0 library's
  `MTPServerAssemblyATLib/OPCUABaseNodeIDType/OPCUA*NodeIDType` resolves as well as the 1.1 one.
  `MtpProfile.NodeIdTypeLibPrefix` is removed — nothing reads it any more.
- The panel reads every document through `MtpLoader`: an MTP 2.0 file now loads with the 2.0 profile instead
  of coming out empty, and a file declaring an unsupported version (e.g. `Manifest.Base` 2.1.0) is refused
  with its reason in the panel's error line instead of being read as 1.1. An endpoint write re-reads the
  document as the version in use.
- `MtpProfile.ResolveAccess` returns `byte?`; null (nothing declared) becomes access 0 plus one warning per
  service or procedure. `Mtp11Profile` never returns null. `MtpLoader.ProfileFor(version)` is public.

### Fixed

- Repacking an MTP 2.0 container after an endpoint edit no longer fails verification. `ContainerRepacker`
  checked the new endpoint with the MTP 1.1 profile only, which finds no server in a 2.0 manifest; it now
  uses the profile of the file's own version. The safety rules are unchanged: a manifest that does not
  declare the expected endpoint is still refused and the original left untouched.

## [1.0.1] - 2026-08-21

### Changed

- Build now emits an XML documentation file next to the assembly and inside the package, so the
  `///` comments reach consumers and IntelliSense. The switch also enables `IDE0005`, so an unused
  `using` fails the build from now on.
- **Every public and protected member under `src/` is now documented**, and `CS1591` is enforced
  there — an undocumented new member fails the build. Test projects are exempt from `CS1591` only
  (xUnit method names are already full sentences); they keep the documentation file, and so
  `IDE0005`, switched on.
- Restore is pinned with `packages.lock.json` (`RestorePackagesWithLockFile`), so the transitive
  graph that `Directory.Packages.props` never names is locked rather than re-resolved per machine.
- Added a repository `nuget.config` that clears inherited feeds, restores from nuget.org only, and
  declares package source mapping.
- `global.json` now pins .NET SDK **10.0.400** (was 10.0.302, which is no longer installed). The
  `rollForward: latestFeature` policy is unchanged, so the pin still resolves to the highest 10.0.x
  feature band — it is what let the 10.0.302 → 10.0.400 swap go unnoticed. Switch to `latestPatch`
  if a new feature band should fail the build until it is adopted deliberately.

### Fixed

- Repaired latent XML documentation defects that were invisible until the documentation file was
  switched on: a bare `&` in a `<summary>` (malformed XML), `<paramref>` tags naming a property and
  a private field rather than parameters, six `cref` attributes that resolved to nothing, and two
  partially documented parameter lists.
- Corrected the analyzer-policy comment in `Directory.Build.props`. It claimed style (`IDE*`) and
  analyzer (`CA*`) rules "do not fail the build"; `TreatWarningsAsErrors` in fact escalates both to
  errors, verified by planting a `CA2200` and an `IDE0059` violation.

## [1.0.0] - 2026-08-18

### Added

- Docked panel showing each service in an MTP-compliant PEA, with live state, current/requested procedure, and operation/source mode
- Two acquisition routes for the source MTP: an "Open MTP file" picker, or following whatever `.aml`/`.amlx` document is already open in the editor
- OPC UA connection layer with certificate trust decisions (reject / accept once / trust permanently), automatic reconnect on a dropped session, and namespace resolution at connect time
- Arm/disarm gating before any command can be issued, and a per-service command surface driven by the VDI/VDE/NAMUR 2658 Blatt 4 service state machine
- Endpoint resolution from the MTP's declared OPC UA server, with write-back to the container or the editor's live document
- Settings window for connection defaults, security mode, and identity; credentials stored via Windows Credential Manager
- Theming that follows the host editor's MahApps/ControlzEx theme

# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- `MtpVersionDetector` (Core): decides whether a document is MTP 1.1 or MTP 2.0 before extraction —
  from the manifest declaration (exact whitelist: `VDI/VDE/NAMUR 2658-1:Manifest` 1.1.0,
  `ModuleTypePackage:Manifest.Base` 2.0.0), inferred from the aspect structure when nothing is declared,
  or forced by the user. Any other declared version or manifest identifier is refused with a reason and
  can never be forced. Not wired into extraction or the panel yet.
- Test fixtures: the paired TIA Portal Bohrmodul export as MTP 1.1 and MTP 2.0 (`TiaBohrmodul_Mtp11`,
  `TiaBohrmodul_Mtp20`, `.aml` and `.mtp`), and four synthetic version-detection fixtures.
- `MtpLoader` (Core): the single entry point that detects the version, picks its profile and extracts.
  The result carries the `MtpVersionInfo` on success and on refusal; `PeaModel` gains `Version`. A
  recognised MTP 2.0 file fails with a reason until the 2.0 profile exists. Not called by the panel yet.
- Node-ID kind fallback (`NodeKindResolver`, Core): an OPC UA item's `Identifier` with no derived
  node-ID attribute type, or only the base `OPCUABaseNodeIDType`, now takes its kind from
  `AttributeDataType` (`xs:string` → String, `xs:ID` → Guid, `xs:base64Binary` → Opaque, integer types →
  Numeric), and the file gets one VDI/VDE/NAMUR 2658 Blatt 5.1 Table 33 conformance warning. The TIA
  Portal 1.1 export becomes bindable — before, all of its nodes came out `Unknown` and were rejected.

### Changed

- Extraction reads through a per-version `MtpProfile` (`Core/Mtp/Profiles/`): `MtpModelExtractor.Extract`,
  `EndpointResolver.Resolve` and `ConformanceChecker.Check` now take the profile, and `Mtp11Profile` holds
  the existing MTP 1.1 class paths and steps unchanged. No behaviour change for 1.1 files.
- An explicit node-ID attribute type is matched on its last path segment, so the MTP 2.0 library's
  `MTPServerAssemblyATLib/OPCUABaseNodeIDType/OPCUA*NodeIDType` resolves as well as the 1.1 one.
  `MtpProfile.NodeIdTypeLibPrefix` is removed — nothing reads it any more.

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

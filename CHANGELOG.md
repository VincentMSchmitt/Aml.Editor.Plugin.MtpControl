# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - 2026-08-18

### Added

- Docked panel showing each service in an MTP-compliant PEA, with live state, current/requested procedure, and operation/source mode
- Two acquisition routes for the source MTP: an "Open MTP file" picker, or following whatever `.aml`/`.amlx` document is already open in the editor
- OPC UA connection layer with certificate trust decisions (reject / accept once / trust permanently), automatic reconnect on a dropped session, and namespace resolution at connect time
- Arm/disarm gating before any command can be issued, and a per-service command surface driven by the VDI/VDE/NAMUR 2658 Blatt 4 service state machine
- Endpoint resolution from the MTP's declared OPC UA server, with write-back to the container or the editor's live document
- Settings window for connection defaults, security mode, and identity; credentials stored via Windows Credential Manager
- Theming that follows the host editor's MahApps/ControlzEx theme

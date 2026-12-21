# 14. The shared MTP base is named MtpKit

## Status

Accepted (2026-12-21). Replaces the names that ADR-0002, ADR-0005, ADR-0006 and ADR-0007 gave.

## Context

ADR-0002 named the shared MTP base `Engineerium.Mtp`, after rejecting `Aml.Mtp` and `Mtp`. Since then its aim has changed: the base is to be published as open source and to serve work with MTPs in general, not only the three AML Editor plugins. A name that starts with the author's brand reads as an internal package.

No sub-issue of MTP Control 2.0.0 has started, so no code, package or folder carries the old name yet.

Checked on 2026-12-21:

- The package IDs `MtpKit` and `MtpKit.OpcUa` are free on nuget.org.
- "MTP" has other meanings. In .NET it is also Microsoft Testing Platform, and elsewhere Media Transfer Protocol. Projects named MTPKit exist for the latter in Swift and Rust, none on nuget.org.
- PI (PROFIBUS Nutzerorganisation) lists MTP among its technology trademarks. Its trademark rules of 2026 were not read.

Options weighed and rejected:

- **Keeping `Engineerium.Mtp`.** It contradicts the aim.
- **`ModuleTypePackage`.** It cannot be mistaken for another MTP, but the author did not want it.
- **`MtpSharp`.** It sits one prefix away from the NuGet package `LibMtpSharp`, a Media Transfer Protocol wrapper.

## Decision

We will name the shared MTP base **MtpKit**, because the name carries no brand and reads as one family of packages.

- The packages are `MtpKit` (the core), `MtpKit.OpcUa` (the adapter), `MtpKit.SimulatedPea` and `MtpKit.SimulatedPea.Host`.
- The repository is `C:\Dev\AMLEditor Plugins\MtpKit` on vDOS.
- Plugins map `MtpKit*` to the local feed. The Release package check fails on a `MtpKit*` dependency and on a missing `MtpKit.dll`.
- The shared workspace is `%LOCALAPPDATA%\MtpKit\Workspace\`.

Everything else in ADR-0002, ADR-0005, ADR-0006 and ADR-0007 stands. The finding prefix `EMTP` is not changed by this record.

## Consequences

- Where ADR-0001 to ADR-0008 and ADR-0013 say `Engineerium.Mtp`, read `MtpKit`. Their text stays as it was merged.
- The name contains a trademark of PI. PI's trademark rules must be read before the base is published. If they forbid the name, it changes again, and that costs more once code and packages exist.
- People who search for the name also find Media Transfer Protocol projects.
- A base for MTPs in general may need a different cut than one for three plugins, for example where the editor workspace lives. That is not decided here.

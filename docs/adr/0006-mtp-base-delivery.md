# 6. The MTP base reaches the plugins as a NuGet package bundled into each plugin package

## Status

Accepted (2026-12-14)

## Context

The shared MTP base (`Engineerium.Mtp`, `Engineerium.Mtp.OpcUa`, the test-only `Engineerium.Mtp.SimulatedPea` and its stand-alone program `Engineerium.Mtp.SimulatedPea.Host`) is used by three AML Editor plugins that release on their own schedules: MTP Control, MTP Verification and MTP POL. None of the four repositories has a remote, and everything is built on one Windows machine.

The AML Editor (6.4.3.8, .NET 10) loads each plugin into its own load context from the plugin's folder, so two plugins can carry different versions of the base. Its Plugin Manager installs a plugin package and any dependencies its `.nuspec` names, but only from nuget.org and the plugin's own source. MTP Control and MTP Verification are published on nuget.org by Prof. Drath (`RDrath`); MTP Control's package is self-contained, as are 8 of the 11 AML Editor plugins there. Microsoft's guidance for plugins is to copy every dependency into the plugin's folder.

An earlier shared `PluginKit` broke loading. Its cached packages held only their own DLLs; the likely cause is that the consuming plugin's package named the kit as a dependency, which the Plugin Manager could not resolve from the feed the kit lived on. Nothing in the build enforced the packaging rules, which existed only as prose.

NuGet caches a restored version once and never re-reads it, so a re-packed version is silently ignored on the machine that built it.

Options weighed and rejected:

- **One repository for the base and all plugins.** No feed, one commit per change, but every plugin must follow each breaking base change at once.
- **A git submodule.** Pinned per commit, but needs a reachable remote and brings detached-HEAD and pointer traps.
- **Shared source compiled into each plugin.** No shared DLL, but nothing is pinned and there is no single base binary to test.
- **The base as a `.nuspec` dependency of each plugin.** The base would have to be on nuget.org, beside Prof. Drath's packages, and the PluginKit failure would be one missing package away.
- **nuget.org or GitHub Packages as the base's feed.** No plugin user needs the base on a public feed once it is bundled; GitHub Packages needs a classic token even to restore a public package.
- **A switch from package to project reference while developing.** Not official guidance; it rewrites lock files and fails locked restores.

## Decision

We will publish the base from its own repository as NuGet packages to a local folder feed, and bundle it into each plugin package, because each plugin then pins the base and moves when it chooses, while every published plugin stays self-contained.

- The repository is `C:\Dev\AMLEditor Plugins\Engineerium.Mtp` on vDOS, without a remote until the plugins go online.
- The feed is the hierarchical folder `C:\Dev\AMLEditor Plugins\Packages\`, apart from the Plugin Manager's `Plugins\`. Plugins map `Engineerium.*` to it and everything else to nuget.org.
- Plugins reference the base with `PrivateAssets="all"` and copy every copy-local DLL into their package. No plugin package ever names an `Engineerium.*` dependency.
- Every plugin's Release build checks the package it just packed and fails on an `Engineerium.*` dependency, a missing `Engineerium.Mtp.dll`, any assembly the editor ships itself, or test-only code.
- The four packages share one SemVer 2.0.0 version, with a changelog and a git tag per release, and an assembly version of the major number only. The base starts at 0.1.0 and becomes 1.0.0 when MTP Control 2.0.0 ships on it. A version is never packed twice.
- Unreleased base changes reach a plugin as pre-releases (`-dev.N`), packed by one script.
- The simulated PEA reaches test projects as a package, and its stand-alone program reaches prove-it as a .NET local tool pinned in each plugin repository.

## Consequences

- A plugin is reproducible from its own commit: the base version, the lock file hashes and the simulated PEA's tool version are all pinned there.
- Every base change costs a pack and a version bump, also while MTP Control 2.0.0 is being built; the pre-release script keeps that to one command.
- A new base reaches the editor only through a plugin `<Version>` bump; installed plugins may run different base versions, which the load contexts allow because the base holds no XAML.
- The packaging rules become a build failure instead of a note. MTP Control and MTP POL stop shipping their own `Aml.Engine.Resources.dll`, and MTP Verification's packaging step changes to bundle package DLLs.
- The feed folder lives outside git. A lost feed is rebuilt from the tags, and the lock files then record one hash change.
- Each plugin repository gains a second package source, a tool manifest and a version property for the base.

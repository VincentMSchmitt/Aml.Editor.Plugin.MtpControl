# 2. A shared MTP base as a core and an OPC UA adapter, holding MTP knowledge only

## Status

Accepted (2026-12-14)

## Context

Three AutomationML Editor plugins work with MTPs. MTP Control reads the MTP itself (version detection, profiles, extraction, conformance checks, repackaging) and operates one PEA over OPC UA. MTP Verification uploads the container to Semodia's validator and carries copies of Control's container reader, preflight, temp workspace, credential and settings stores, relay commands and theming. MTP POL edits a node graph and will later open MTPs and talk to PEAs. MTP Control 2.0.0 is to be built on a shared base whose design also serves the other two.

The editor (6.4.3.8, .NET 10) loads each plugin into its own load context, so two plugins can ship different versions of a base DLL. Each plugin then has its own copy of the base in memory: static state is not shared. Two things still cross between plugins: XAML and `pack://` URIs, which WPF and the editor's fallback resolve by simple name only, and the editor's own assemblies (Aml.Engine, the contract, MahApps), which must stay compile-only. An earlier shared `PluginKit` held the plugin plumbing (container reader, settings, credentials, relay commands, theming), and consuming it as a package broke loading.

The editor gives each plugin its own menu and toolbar. Plugins cannot see each other or talk to each other; they only all hear the editor's document notifications (document, path, saved).

In MTP Control's Core today, the file and model code (`Containers`, `Mtp`, `Endpoint`, about 2,350 lines) uses Aml.Engine only, and the OPC UA code (`Connection`, `Trust`, about 1,530 lines) is the only code that uses the OPC Foundation stack. `IPeaConnection` hands out `Opc.Ua.DataValue` and `StatusCode`, and the settings window uses `Opc.Ua.MessageSecurityMode`.

Options weighed and rejected:

- **A base that also holds the plugin frame** (WPF plumbing, About window, theming). It removes more copies, but brings back the XAML load risk and the `PluginKit` failure, for small amounts of code.
- **Merging MTP Verification into MTP Control**, so only one plugin opens MTPs. It pulls the Semodia sign-in, upload and their windows into Control's release and makes it much harder.
- **Sharing only the file side.** A later POL that monitors PEAs would copy the connection code again.
- **One assembly.** Every consumer would carry the OPC UA stack, Verification included.
- **The names `Aml.Mtp` and `Mtp`.** `Aml.Mtp` reads as AutomationML e.V.'s package; `Mtp` is taken on nuget.org, where "MTP" mostly means other things.
- **Keeping the code prefix `MTPC`.** It reads as "MTP Control", but the rules now belong to the base.

## Decision

We will build a shared MTP base that holds MTP knowledge only (no WPF, no XAML, no editor contract), cut by Ports and Adapters into two assemblies:

- **`Engineerium.Mtp`**, the core, depending on Aml.Engine only (compile-only): containers, preflight and repackaging, the manifest and version detection, the profiles and the class catalogue, the data assembly set and extraction, endpoint resolution and write-back, findings (rules and conformance checker), the value store, the write path with its gates, the service state machine, and the **port** through which the core talks to a live PEA in its own types.
- **`Engineerium.Mtp.OpcUa`**, the adapter, depending on the core and the OPC Foundation stack: it implements the port (session, subscriptions, node resolution, retries) and holds the certificate trust store.

We chose this because the core then carries no transport dependency, can be tested against a fake port, and serves a plugin that only reads files without the OPC UA stack. With it we will:

- keep **one MTP workspace on disk** for all MTP plugins: every plugin opens through the same open step, finds every open MTP and its container origin there, and may save and repack it. Operating-system file locks keep it consistent: one editor per container, and an idempotent repack under a short exclusive lock. The protocol is decided separately;
- translate every OPC UA type in the adapter, so the public interface uses the base's own types only;
- record each variable's **channel** (operator, external, internal) in the catalogue, and let each plugin open its **write session** as one party: MTP Control as operator;
- give each connecting plugin its own OPC UA application identity: the base takes the application name and the trust folder as parameters;
- give findings the prefix **`EMTP`** plus four digits, one rule list owned by the base. A plugin's own checks take its own prefix;
- keep the public interface small: the workspace, loading, the model types and catalogue, the rule list, the port, the value store's `Read`, the typed views, the write session, and in the adapter one factory and the trust store. Everything else is `internal`.

Each plugin keeps its frame: menu and toolbar items, dialogs, the hand-off to the editor, settings, credentials, theming, its own UI, and its orchestration (in MTP Control the modules `LoadedMtp`, `PeaConnection`, `SafetyPosture`, `ActionLog`, `AlarmLog` and `MtpFiles`, which replace `PeaController`; ADR-0008). MTP Verification stays a plugin of its own on the base.

## Consequences

- A new MTP rule, data assembly class or protocol fix is made once and reaches every plugin with its next release.
- No plugin compiles against the OPC UA stack. A stack update is a change inside the adapter only.
- The base has a version of its own besides each plugin's. How it reaches the plugins (feed, submodule, one repository) is decided separately.
- Moving code out of MTP Control's Core needs the `Mtp` ↔ `Endpoint` cycle broken, the temp and PKI folder names turned into parameters, and the public surface cut down from "everything public" to the list above.
- The shared workspace on disk brings concurrency that does not exist today: several plugins and possibly several editor windows on one container. It needs a locking protocol before it is built.
- Model design changes in two places: finding codes are `EMTP` instead of `MTPC`, and "only operator variables are writable" becomes MTP Control's choice of write session, not a property of the catalogue.
- A plugin keeps duplicated frame code (relay commands, settings store, About window). That is accepted, because it is small.

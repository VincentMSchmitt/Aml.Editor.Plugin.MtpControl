# 1. Data assemblies as one generic record described by a class catalogue

## Status

Accepted (2026-12-14)

## Context

The plugin must hold every runtime feature of MTP 1.1.0 and 2.0.0 for one PEA. Today it knows two data assembly classes: `ServiceControl`, folded into `ServiceModel`, and `ProcedureHealthView`, folded into `ProcedureModel`. Each is found by one exact class path, and each keeps its variables as a dictionary from name to `NodeRef`. Warnings are free text that no view shows.

MTP 1.1 has 41 data assembly classes in scope and MTP 2.0 has 54. They are built from about 15 recurring variable groups (operation mode, source mode, interlock, limits, scale and unit, apply handshake, index …) and from inheritance: `AnaMon` derives from `AnaView`, `MonBinVlv` from `BinVlv`. Below `DataAssembly/` the class paths are the same in both versions, except the lock views. Most classes appear on no real PEA available for testing.

Three options were weighed:

- **One C# class per data assembly class.** This is what MTPPy2, Polaris and the AASX viewer do. The compiler checks variable names, but most of the 54 classes would be nothing but data, the extractor would need one factory branch per class, and a new class would mean new code in several places.
- **A fully generic record with no knowledge of the classes.** This is what Orchestrion and Recipol do. Nothing could then say which variable is a command, which gate guards a write, or which variables a view needs.
- **A generic record described by a class catalogue.** This is the chosen option.

The spec words its recognition rules as "derived from" `DataAssembly`, and Aml.Engine supports derivation (`ClassIsDerivedFrom`). The 1.1 sheet prints two different paths for `MonBinDrv` and `MonAnaDrv`.

## Decision

We will hold every data assembly as one generic record (class, identity, tag, variables) and describe the classes in a **class catalogue** written in C#. The catalogue is keyed by a version-neutral class enum. Each entry gives the class's base class, its variable groups, its path below `DataAssembly/` (with a 2.0 override for the lock views) and its version differences. For each variable it gives the expected data type, the write kind and the gate variables. We chose this because the spec itself is built from variable groups and inheritance, not from 54 unrelated shapes. It keeps a single extraction path, and typed code then exists only where there is behaviour: one typed view per variable group.

With it we will:

- recognise a class by walking its base-class chain in the file to the nearest class the catalogue knows. A vendor-derived class is treated as its spec ancestor, with an Information finding;
- keep a class nobody knows as an *unrecognised* data assembly: read-only, with a Warning finding;
- model each variable as either *linked* (an OPC UA node) or *fixed* (a value in the file);
- keep every data assembly once, in one set on `PeaModel`, with services, procedures, parameters, report values, process values, the identity label and alarms pointing into it;
- extract in two stages: first the set, then the service-side readers that join to it by `RefID`;
- read live values through one value store and write through one write path. The value store judges quality and also answers fixed variables. The write path takes the write kind, the gate and the variable's channel from the catalogue, and writes only the channel of its write session;
- replace free-text warnings with **findings**: a rule (stable `EMTP` code, title, default severity Error, Warning or Information, clause per version) and an occurrence (code, subject, message). They are kept as file findings on the model and connection findings on the controller.

## Consequences

- A new class or a renamed variable is one catalogue entry, not a new type plus a factory branch. A profile never branches per class: it supplies only its library name and its three version steps.
- The compiler no longer catches a misspelt variable name. A test must compare the catalogue with the operator-channel matrix, and the views must read variables through the catalogue, not through string literals.
- `ServiceModel` and `ProcedureModel` stop holding their own variable dictionaries. They point at their data assemblies, and the `ServiceState` decoders become variable-group views on the value store. `PeaController`'s hard-coded subscription list and its `Accumulator` go away.
- Every linked variable is bound at connect the same way. This removes the gap where procedure `WQC` was routed but never bound.
- The warnings view can sort, filter and link by code, and tests assert codes instead of sentences. Every existing warning needs a rule.
- The code lives in the shared base `Engineerium.Mtp` (see the record *A shared MTP base as a core and an OPC UA adapter*). MTP Control writes only on the operator channel because it opens its write session as operator.

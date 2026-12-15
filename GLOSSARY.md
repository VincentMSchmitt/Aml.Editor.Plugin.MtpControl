# MTP Control

MTP Control is an AutomationML Editor plugin that monitors and operates one PEA, described by its MTP (MTP 1.1 or MTP 2.0), on the operator channel. It is built on the shared MTP base.

## Language

### PEA and its description

**PEA**:
A Process Equipment Assembly: one module of a modular process plant, described by its MTP and run by its own controller, which a client reaches through an OPC UA server.
_Avoid_: module, PLC, device

**Runtime feature**:
Anything an MTP describes that a client can read, write or command on a live **PEA**: service state and commands, parameters, report values, process values, data assemblies, alarms, the identity label, session monitoring.
_Avoid_: feature, capability

**Data assembly**:
One instance in an MTP of a **Data assembly class**: a named, fixed set of **Variables** with a fixed meaning, such as one valve, one indicator or one service's control interface.
_Avoid_: data object, DA instance, tag

**Data assembly class**:
The kind of a **Data assembly** as the spec defines it (`AnaView`, `MonBinVlv`, `ServiceControl`), the same in MTP 1.1 and 2.0 even where its library path differs. A class may derive from another and inherit its **Variables**.
_Avoid_: DA type, SUC, faceplate type

**Unrecognised data assembly**:
A **Data assembly** whose class derives from no **Data assembly class** of the file's MTP version. Its **Variables** are shown but never written.
_Avoid_: unknown DA, custom data assembly

**Variable group**:
A set of **Variables** that several **Data assembly classes** share with the same meaning, such as the operation mode block, the interlock block or the limits block.
_Avoid_: block, mixin, feature set

**Variable**:
One named value of a **Data assembly** (`VOut`, `StateCur`, `VUnit`). It is either a **Linked variable** or a **Fixed variable**.
_Avoid_: attribute, tag, data item

**Linked variable**:
A **Variable** whose value lives on the **PEA** and is read or written over OPC UA.
_Avoid_: dynamic attribute, online variable

**Fixed variable**:
A **Variable** whose value is written in the MTP file itself and never changes at runtime, such as a fixed unit or scale.
_Avoid_: static attribute, constant, literal

### Channels and writes

**Operator channel**:
The set of variables on a **PEA** that a human operator writes from an HMI, named with the suffix `Op` (`CommandOp`, `VOp`, `ApplyOp`, `OpenOp`). MTP Control writes only these.
_Avoid_: Op mode, manual channel

**External channel**:
The set of variables on a **PEA** that a process orchestration layer writes, named with the suffix `Ext` (`CommandExt`, `VExt`, `ApplyExt`). They count only while a service is in Automatic mode with source External.
_Avoid_: POL channel, automatic channel

**Internal channel**:
The set of variables on a **PEA** that its own control logic sets, named with the suffix `Int` (`VInt`, `ApplyInt`). No client writes them.
_Avoid_: automatic channel, PLC channel

**Write session**:
A connection's right to write on exactly one channel of a **PEA**, as one party: an operator on the **Operator channel** or an orchestration layer on the **External channel**. Writes to variables of any other channel are refused.
_Avoid_: write mode, write access

**Write verdict**:
The answer to "may this write go to the **PEA** now?": allowed, or refused with a **Reason code**.
_Avoid_: permission, can-write flag, gate result

**Operate write**:
A write or command that changes what the **PEA** does now, such as starting a service, opening a valve or applying a parameter. It needs the panel to be **Armed**, nothing more.
_Avoid_: normal write, simple command

**Disruptive command**:
A service command that interrupts what the **PEA** is doing: Hold, Stop or Abort. It needs the panel to be **Armed** and a confirmation.
_Avoid_: dangerous command, critical command

**Configuration write**:
A write that changes how the **PEA** monitors or controls, not what it does now, such as an alarm limit, a controller's tuning, shelving an alarm or a **Takeover**. It needs the panel to be **Armed** and is always confirmed, showing the old and the new value.
_Avoid_: settings write, parameter change, engineering write

**Confirmed**:
A write whose result the **PEA**'s own feedback shows, such as `VOut` equal to `VReq` or the service in its new state. A command bit returning to 0 does not make a write confirmed.
_Avoid_: acknowledged, accepted, done

**Not confirmed**:
A write whose result the **PEA**'s feedback did not show within the timeout. It is a connection **Finding**.
_Avoid_: failed, rejected, timed out

**Action log**:
The record of every write the plugin attempted on a **PEA**, with its time, target, old and new value, and outcome (**Confirmed**, **Not confirmed** or refused).
_Avoid_: audit trail, history, event log

### Safety posture

**Safety posture**:
Whether the panel is in the **Monitor posture** or **Armed**, together with the rules that decide from it whether a write may go now: its write class and the confirmation that class needs.
_Avoid_: safety mode, lock state

**Monitor posture**:
The panel's state in which it shows a **PEA** but sends nothing to it. It is the default, and the panel returns to it on disconnect, on connection loss and when another PEA is loaded.
_Avoid_: read-only mode, view mode

**Armed**:
The panel's state, entered deliberately by the operator, in which writes may reach the **PEA**. It is the opposite of the **Monitor posture**.
_Avoid_: control mode, unlocked, enabled

**Operator station level**:
The number that stands for one operator station in a **PEA**'s `OSLevel`. 0 is the PEA's local panel; the plant chooses the others. A station may write to a **Data assembly** only when its `OSLevel` holds that station's number.
_Avoid_: OS level, user level, access level

**Takeover**:
Writing the plugin's own **Operator station level** into every `OSLevel` of a **PEA**, so that its writes are allowed. It is a **Configuration write** and never happens by itself.
_Avoid_: login, claim, acquire control

### Monitoring

**Always-live variable**:
A **Linked variable** the plugin keeps current for as long as it is connected to the **PEA**, whatever is on screen, because a gate, an alarm or a summary in the panel needs it.
_Avoid_: core variable, permanent subscription, hot tag

**On-view variable**:
A **Linked variable** kept current only while a view in the panel shows its **Data assembly**, or while a pending write or the **Session watch** needs it. Otherwise it is **Not live**.
_Avoid_: lazy variable, detail tag, on-demand subscription

**Not live**:
The state of a value shown with no current updates behind it: the connection has a gap, the **PEA** refused to monitor it, or it is an **On-view variable** no view shows. It carries the time it was last current.
_Avoid_: stale, frozen, offline, old

**Session watch**:
A **PEA** watching one client's OPC UA session with a timeout, and reacting as its vendor decided when that session falls silent or closes. MTP Control registers its session for the watch only while **Armed**.
_Avoid_: watchdog, heartbeat, life sign, session monitoring (alone)

### Structured and array values

**Multiplexing**:
How MTP shows an array: one **Array element** at a time, chosen by an index that the **PEA** holds once for all clients. The session list of the **Session watch** works the same way.
_Avoid_: paging, stepping

**Array element**:
The value at one position of an array **Data assembly**.
_Avoid_: element (alone), entry, item

**Current index**:
The position the **PEA** shows now in an array **Data assembly**. Every client sees the same one.
_Avoid_: current element, cursor

**Index selection**:
Writing the position a client wants an array **Data assembly** to show. The **PEA** keeps it within its limits.
_Avoid_: stepping, paging

**Structure member**:
One named part of a structured value, such as `Name` in a material record. All members of a structure have a simple type; structures never contain structures.
_Avoid_: member (alone), field, child attribute

### Alarms

**Alarm**:
A condition on a **PEA** that an MTP 2.0 file describes for the operator to notice, with an **Alarm message**, an **Alarm severity** and whether it needs to be **Acknowledged**. It is either a **Base alarm** or a **Managed alarm**. MTP 1.1 has no alarms.
_Avoid_: event, message, notification, fault

**Base alarm**:
An **Alarm** that the client raises itself when a linked **Variable** equals the alarm's trigger value. The client keeps its state; its acknowledgement never reaches the **PEA**.
_Avoid_: client alarm, simple alarm, local alarm

**Managed alarm**:
An **Alarm** whose state the **PEA** keeps in an `AlarmMgmt` **Data assembly**: active, acknowledged, shelved, suppressed, out of service. The client changes it only by command.
_Avoid_: PEA alarm, full alarm, smart alarm

**Alarm severity**:
The urgency the **PEA**'s maker gave an **Alarm**, a number from 1 (lowest) to 1000 (highest).
_Avoid_: severity (alone), priority, alarm class

**Acknowledge**:
The operator's statement that they have seen an **Alarm**. It changes the alarm's state, not the process.
_Avoid_: confirm, reset, clear, accept

**Alarm message**:
The text an MTP gives an **Alarm** for the operator, held once per language in the file's text set.
_Avoid_: alarm text, description, label

**Alarm log**:
The record of every state change of every **Alarm** on a **PEA**: raised, **Acknowledged**, returned, shelved and so on, with its time, the old and new state, and whether the PEA or the operator caused it.
_Avoid_: alarm history, event log, journal, action log

### Identity

**Identity label**:
The **Data assembly** through which a **PEA** tells who it is: maker, product, revisions, unit, health and a counter of configuration changes. The operator may set its asset ID, component name and device class.
_Avoid_: nameplate, PEA info, device label

**Identity check**:
The comparison of a **PEA**'s **Identity label** with its MTP when connecting: the same maker and product (type), and a compatible device revision (version).
_Avoid_: verification, handshake, compatibility test

**Identity verdict**:
The result of an **Identity check**: compatible, compatible with a newer PEA, incompatible, or not checkable. Incompatible and not checkable keep the panel from being **Armed** until the **PEA** is **Accepted**.
_Avoid_: identity status, check result

**Accepted PEA**:
A **PEA** whose **Identity verdict** is incompatible or not checkable, and which the operator has deliberately allowed to be **Armed** for the current connection. The acceptance ends when the connection does.
_Avoid_: trusted PEA, forced PEA, override

### Findings and the panel

**Finding**:
Something the plugin noticed about an MTP file or a connection that it could not use as the spec describes. Every finding has a **Reason code** and a **Finding severity**. File findings come from loading; connection findings come from connecting.
_Avoid_: warning, issue, diagnostic, error

**Reason code**:
The stable code of one kind of **Finding**, `EMTP` plus four digits. It is never reused.
_Avoid_: error code, warning ID, rule number

**Finding severity**:
The effect of a **Finding** on the plugin: Error (a runtime feature is lost), Warning (a runtime feature is degraded) or Information (something was accepted and nothing is lost).
_Avoid_: severity (alone), level, priority, criticality

**Seen**:
A **Finding** the operator has looked at on this computer: leaving the Findings tab marks every finding it listed as seen. A seen finding leaves the counts but stays listed until its cause is gone. Nothing is sent to the **PEA**.
_Avoid_: acknowledged, read, dismissed

**Badge**:
A small framed tag beside a text in the panel that carries one fact, such as a state, a source, a data assembly or a count. Its colour follows the meaning, but the meaning never rests on colour alone. An element of the panel has one text; everything else it shows is a badge.
_Avoid_: chip, flair, tag, pill

### Files and packages

**MTP base**:
The shared library of MTP knowledge that every MTP plugin is built on: opening and checking MTP files, the **Data assembly** model, **Findings** and talking to a live **PEA**. Each **Plugin package** carries its own copy.
_Avoid_: shared kit, common library, framework

**Plugin package**:
The package of one AML Editor plugin that the editor's Plugin Manager installs. It holds everything the plugin needs to run, the **MTP base** included, and no **Editor assembly**.
_Avoid_: plugin build, release, nupkg (alone)

**Editor assembly**:
An assembly the AML Editor brings itself and shares with every plugin, such as the AML engine, the plugin contract and the window toolkit. Plugins compile against it but never carry it.
_Avoid_: host DLL, framework assembly, shared dependency

**MTP workspace**:
The one place on disk where opened MTP containers are unpacked for editing, shared by every MTP plugin. Each open container has one **Workspace entry** there.
_Avoid_: temp folder, cache, scratch directory

**Workspace entry**:
The part of the **MTP workspace** that belongs to one open MTP container: the unpacked AML document and its **Container origin**. One AML Editor at a time may edit through it; another editor is refused.
_Avoid_: session folder, temp copy, cache entry

**Container origin**:
The MTP container that an unpacked AML document in the **MTP workspace** came from. Saving the document **Repacks** that container.
_Avoid_: source file, parent file

**Repack**:
Writing a saved AML document from a **Workspace entry** back into its **Container origin**, replacing the container's manifest and keeping the previous container as a backup. It happens on every save and never overwrites a container that another program changed meanwhile.
_Avoid_: re-zip, export, publish, write-back

### Testing

**Simulated PEA**:
A stand-in **PEA** that behaves as the spec says and can be made to fail on purpose, so every **Runtime feature** can be tested and shown without a real plant. It runs inside the tests or on its own, serving a **Scenario**.
_Avoid_: mock PEA, fake server, test PLC, demo PEA

**Scenario**:
A named, fixed make-up of a **Simulated PEA**: which **Data assemblies** it holds, in which MTP version, and how it starts.
_Avoid_: test case, demo, profile

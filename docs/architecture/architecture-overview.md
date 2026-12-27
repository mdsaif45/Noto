# Architecture Overview

**Status:** Draft
**Last updated:** 2026-11-30 (audited against `main`: implementation status, projects, performance budgets, open questions)
**Decisions:** [ADR-001](../decisions/ADR-001-native-windows-stack.md),
[ADR-003](../decisions/ADR-003-sqlite-data-access.md),
[ADR-005](../decisions/ADR-005-context-engine.md)

---

## Implementation status

> **Added 2026-10-05, measured on `main` @ `6917692`; rows re-measured on
> `main` @ `a073573`, 2026-11-30.** This document describes
> the **target** architecture. Several components below are designed but not
> built, and the code differs where noted. Nothing in this section changes the
> design; it stops the design being read as the current state.

| Described below | On `main` today |
|---|---|
| `WindowCoordinator` owns every window (*The four surfaces*) | **Partly built.** A small `WindowCoordinator` carries out every activation request for the one workspace window — the hotkey's toggle and a second launch (#16 slice 5, A17). `App.xaml.cs` still creates and docks the workspace window, and creates the Open Bar's handle window (#185); window behaviour lives in `Noto.Platform.Windows`. Only the sidebar surface exists: there are no floating, contextual or capture windows |
| Single process (*Shape*) | **Built (A17, ADR-013).** One process per data root: a named mutex decides the owner before the database opens; a second launch hands its request over one local named pipe and exits |
| Command dispatch and events, e.g. `NoteCreated` (*Commands and events*, *Data flow*) | **Built** (#21). The registry, dispatcher and event hub exist. The composition root registers 27 commands (the tag commands exist in `Noto.UseCases` but no surface calls them yet), 19 of which announce one of 16 events. One subscriber exists, on `NoteMoved` (the recent move targets); the window refreshes by re-reading. Queries stay direct |
| `NoteService`; a repository using Dapper (*Data flow*) | **Not as described.** Handlers carry the rules; repositories use hand-written SQL on `Microsoft.Data.Sqlite`. Dapper was removed |
| Database and file I/O on the thread pool (*Threading*) | **Partly built.** Backup, export, import, restore and the picture sweep run on the thread pool. Ordinary database work (notes, folders, search) is synchronous on the UI thread |
| Startup phases: tray in phase 1, window created lazily (*Startup*) | **Not as described.** The data root is claimed first and the activation pipe started (A17); the failure record is read for a crash loop (#10); then the database opens, settings load and the six global hotkeys register before the window, but the window is created and activated eagerly in `OnLaunched`. The tray icon is added after the window and its coordinator exist, not in phase 1 (#16 slice 7, ADR-014). A start at sign-in (`--login`, ADR-015) creates the window hidden and never activates it until the user asks |
| Error policy: an unreadable database is refused with a message; unhandled exceptions are logged and open notes saved (*Error handling*) | **Built** (#10, on #7's log). A database that cannot start is refused with a message naming the file. An unhandled exception is recorded, the open note saved once and Noto ended once. There is no restart. A Noto that failed three times soon after a start, within half an hour, stops instead of failing again and asks whether to start anyway (`CrashLoop`) |
| FTS5, attachment files, logging in Infrastructure (*Projects*) | **Built.** Logging (#7, `RollingFileLog`), FTS5 (schema v4, ADR-018) and the files beside the database (`AttachmentStore`, ADR-019 §4). There is no `Attachments` table: a note refers to its pictures from its text |

## Shape

Noto is a **single-process desktop application**. No services, no background
daemon, no microservices. One process per data root, several windows. The only
IPC is one local named pipe used for single-instance activation: a second
launch hands its request to the running Noto and exits (ADR-013).

```
  +----------------------------------------------------------+
  |                   Noto.Windows                            |
  |   WinUI 3 app: startup, composition root, XAML, views     |
  +----------------------------------------------------------+
  |                   Noto.UseCases                           |
  |   commands, handlers, events, queries (ADR-010)           |
  +----------------------------------------------------------+
  |                     Noto.Core                             |
  |   Note  Folder  Tag  Markdown  Images  Search             |
  |   domain rules and services                               |
  |                                                           |
  |   NO Win32. NO SQL. NO XAML.                              |
  |   NO windows, coordinates, monitors or z-order.           |
  +-------------------------+--------------------------------+
              |                              |
  +-----------v-----------+    +-------------v----------------+
  |  Noto.Infrastructure  |    |   Noto.Platform.Windows      |
  |                       |    |                              |
  |  SQLite, migrations   |    |  P/Invoke, window management |
  |  repositories, FTS5   |    |  hotkeys, tray, login        |
  |  files, settings, log |    |  DPI, monitors, shell        |
  +-----------------------+    +------------------------------+
              |                              |
        +-----v------+              +--------v--------+
        |  SQLite    |              |  Windows APIs   |
        |  + files   |              |                 |
        +------------+              +-----------------+
```

### The two rules

**1. `Noto.Core` depends on nothing platform-specific.**
It defines interfaces; `Infrastructure` and `Windows` implement them.
Dependencies point inward.

**2. `Noto.Core` contains no type that refers to a window, screen, monitor,
coordinate, z-order or presentation surface.** (ADR-009)

A note is not a sidebar note, a floating note or a contextual note. It is a
note, and it may be *presented* in any of those ways — several at once.

Both rules are enforced by architecture tests, not by good intentions.

This is not abstraction for its own sake — principle 9 forbids that. It buys
three specific things:

1. **Testability where it matters.** Domain logic is unit-testable with no UI
   and no desktop session.
2. **A reversible framework decision.** ADR-001 is provisional. If the gate
   fails and Noto moves to WPF, `Core`, `Presentation` and `Infrastructure`
   survive; only `UI` is rewritten.
3. **Additive expansion.** Floating notes (M3) and contextual notes (M6) are
   new presentation kinds, not domain changes. This is what makes deferring
   context to M6 safe rather than merely optimistic.

### What this is not

There is no repository interface per entity, no service interface per service,
no mediator, no event bus. Abstraction appears where there is a second
implementation or a test seam that earns it — nowhere else.

---

## Projects

| Project | Contains | Depends on |
| ------- | -------- | ---------- |
| `Noto.UseCases` | Commands, handlers, events, queries (ADR-010) | Core |
| `Noto.Core` | Domain model and services. Targets plain `net9.0`, so a Windows dependency is impossible rather than merely discouraged | — |
| `Noto.Infrastructure` | SQLite, repositories, migrations, FTS5, files, settings, logging | Core |
| `Noto.Platform.Windows` | All Win32 interop: window management, hotkeys, tray, run at login, shell, DPI, monitors | Core |
| `Noto.Setup` | The installer's window (ADR-008): a .NET Framework program of its own around Velopack's Setup | nothing |
| `Noto.UI` | The design system: tokens, themes, styles and presentation-only controls (ADR-011) | — |
| `Noto.Windows` | The WinUI 3 application: startup, composition root, XAML, views | UseCases, Infrastructure, Platform.Windows, UI |
| `Noto.Core.Tests` | Domain, command and **architecture boundary** tests | Core |
| `Noto.UseCases.Tests` | Use-case and boundary tests | UseCases |
| `Noto.Infrastructure.Tests` | Storage, migration, search, portability tests, and the command handlers against real SQLite | Infrastructure |
| `Noto.Windows.Tests` | Platform primitives, wiring guards that read the application's source, and the architecture enforcement tests below. It reads the built `Noto.Windows`; it does not reference it | Platform.Windows |

**The layer is named `Noto.UseCases`, not `Noto.Application`.** The latter
shadows `Microsoft.UI.Xaml.Application` and forces fully-qualified names
throughout the WinUI project — discovered while building the solution, not
theorised.

A separate `Noto.Presentation` project is **not** created yet. ADR-009's
boundary is currently held by `Noto.Core` targeting plain `net9.0` and by the
architecture tests.

The rules that span layers are checked against the built application in
`Noto.Windows.Tests` (`ArchitectureEnforcementTests`, #20):
- a repository write is reachable only from a command handler (ADR-010);
- `Noto.UI` references no other Noto layer.

The workspace's presentation logic (`NoteStackSession`, `RecycleBin`, `WorkspacePreferences`) lives framework-free in
`Noto.UseCases.Workspace`, so no `Noto.Presentation` project was created for it (2026-11-30).

`Noto.Sync` is **not created yet**. ADR-002 defers sync past v1, and empty
directories for appearance are forbidden.

---

## The four surfaces

One note store, four ways a note can be present:

```
                    +----------------------+
                    |     note store       |
                    +----------+-----------+
                               |
     +-----------+-------------+-------------+-----------+
     |           |                           |           |
  SIDEBAR     FLOATING                  CONTEXTUAL    CAPTURE
  docked      independent               shown with    transient
  topmost     desktop window            its context   input window
  window                                
     |           |                           |           |
     +-----------+-------------+-------------+-----------+
                               |
                    +----------v-----------+
                    |  WindowCoordinator   |
                    |  owns every window,  |
                    |  its position, and   |
                    |  its lifetime        |
                    +----------------------+
```

**`WindowCoordinator` is the only component that creates, positions or destroys
windows.** Everything else requests. This is deliberate: window lifetime bugs
in a multi-window always-on-top application are miserable to diagnose, and a
single owner makes them tractable.

---

## Extension boundary: contextual notes (M6)

Contextual notes are **milestone M6** — after SideNotes parity and hardening.
No context code is written before then.

What exists now is the *boundary* that makes adding it additive:

```
  M6 adds:                              M6 does NOT change:

  Noto.Windows                          Note
    ContextObserver                     Folder
    (foreground / window events)        Tag
         |                              Attachment
         v                              the commands
  Noto.Core                             the events
    ContextResolver  (pure)             the schema for any of them
    BindingMatcher   (pure)
         |
         v
  Noto.Presentation
    a new presentation kind:
    'contextual'  -> NotePresentations
```

Contextual notes arrive as **a new value in `NotePresentations.Kind`** plus a
resolver. The `Note` type does not gain a field. That is the entire point of
ADR-009.

The design itself is recorded in [ADR-005](../decisions/ADR-005-context-engine.md)
and [ADR-006](../decisions/ADR-006-window-binding-identity.md), both held at
**Proposed** and to be re-validated when M6 begins.

---

## Commands and events

Every mutation goes through a command (ADR-010):

```
  sidebar  ─┐
  shortcut ─┤
  hotkey   ─┼─> CreateNote ─> handler ─> repository ─> NoteCreated event
  menu     ─┤                                              │
  URL      ─┘                                    ┌─────────┴────────┐
                                                 v                  v
                                            UI refresh        later: backup,
                                                              sync, context
```

Reads do not go through commands — wrapping queries in command ceremony buys
nothing. Dispatch is an explicit registry, not reflection, because startup time
is a hard budget.

**As built (#21), in `Noto.UseCases.Commands`** (the command and event counts today are in the status table):

- `CommandRegistry` names each command, its handler's `Handle` and, if it has
  one, its event, in the composition root. Registering a command twice throws.
  An event must be a sealed `IEvent`, built from the command and its
  successful result; a command cannot announce anything else. Events are
  delivered by exact type, so an unsealed event type is refused when it is
  registered or subscribed to.
- `CommandDispatcher.Dispatch` runs the handler and, **only on success**,
  publishes the event. A failed result or a throwing handler publishes nothing.
  An unregistered command, or a chain of commands dispatched from subscribers
  deeper than 8, is a programming error and throws. The depth belongs to the
  synchronous chain, not to the dispatcher.
- **Threading is the entry point's concern, not the dispatcher's.** The
  dispatcher knows nothing of the UI thread. `MainWindow` dispatches from its
  own event handlers, which run on the UI thread; an entry point that starts
  on another thread (the activation pipe, later `noto://`) hands its work to the
  UI thread with `UiWork` before it dispatches, because a window's subscribers
  would touch XAML.
- `EventHub` delivers synchronously, in subscription order. A subscriber that
  throws is reported to the log (`EventSubscriberFailed`, types only) and the
  others are still told.

---

## Data flow: creating a note

```
  user types in editor
        |
        v
  MainWindow             autosave: 1 s after the last key, 5 s at most
        |                (Autosave); also on hide and on leaving the note
        v
  UpdateNoteContent      command: validation, UpdatedAt stamp (ADR-010)
        |
        v
  SqliteNoteRepository   hand-written, parameterised SQL
        |
        v
  SQLite                 UPDATE Notes ...
        |
        +--> AFTER UPDATE OF Content trigger --> NotesFts reindexed
```

Search index maintenance is a database trigger, not application code. The index
cannot drift from the content, because nothing can update one without the
other (ADR-003).

---

## Threading

```
  UI thread          XAML, ViewModels, all UI mutation
  thread pool        database I/O, file I/O, search
  WinEvent callback  OS-owned; marshal to UI immediately, do nothing here
```

Two rules that prevent the characteristic failures of this application class:

1. **WinEvent callbacks do no work.** They capture a signal record and marshal
   it. Work in the callback blocks the OS event pump.
2. **Delegates passed to Win32 are rooted in fields.** A collected
   `WinEventDelegate` or `SUBCLASSPROC` causes an access violation on the next
   callback — a crash whose cause is nowhere near its symptom. Microsoft's own
   documentation recommends `GCHandle`.

---

## Startup

Principle 3 allows under one second, cold. The work is staged accordingly:

```
  PHASE 1  minimal            open DB, load settings, register hotkey,
           (must be fast)     create tray icon
                              -> Noto is now responsive to its hotkey

  PHASE 2  deferred           window creation, note list, context observer
           (after first       start, floating note restore
            frame or first
            invocation)
```

The sidebar window is not created until it is first needed. The user's
perception of startup is "the hotkey works", not "everything is loaded".

*As built (2026-11-30):* the staging is the target, not the code. The window is created in `OnLaunched`, after the
hotkeys and before the tray icon (see the status table). What is deferred is the picture sweep and the automatic
backup check, which run a little after the start, off its path.

---

## Error handling

Noto sits in the background on someone's work machine. It must fail quietly and
recover.

| Failure | Response |
| ------- | -------- |
| Database unreadable | Refuse to start rather than risk the data; clear message pointing at the file. **Built (#10):** a message per `StorageFailure` names the file on screen; the log records only the reason; exit 5 |
| Migration fails | Roll back, keep the old database, report; **never** leave a half-migrated store |
| A window fails to create | Log, continue; do not take the application down |
| Context resolution throws | Log, treat as "no context", show nothing |
| Hotkey registration conflicts | Report in settings; the application still works |
| Unhandled exception | Log, attempt to save open notes, restart cleanly. **Built (#10), without the restart:** recorded once, the open note saved once, Noto ended through its one shutdown transition; exit 4 |

**Logs never contain note content or user file paths** (principle 10).

### Failure handling

#10 builds on the log (#7).

**When Noto cannot start.** A database that cannot be opened or brought up to
date (`StorageFailure`) stops startup:
- the user sees a message (`StartupNotice`) saying what went wrong and naming
  the file;
- the log records `StartupFailed` with only the reason and the exception's
  types;
- what the process holds is released, and it exits with code 5.

**The last-chance boundaries.** Every failure Noto does not handle reaches one
`FailureBoundary`:
- `Application.UnhandledException` (XAML callbacks);
- `AppDomain.UnhandledException` (other threads);
- `UiWork`, which every callback Noto queues on the UI thread goes through.
  WinUI routes a queued callback's exception to neither of the others: it ends
  the process with nothing recorded and nothing saved.

The first failure is recorded, the open note saved once with the editor's own
save, and Noto ended through its **one shutdown transition**
(`BeginShutdownOnce`, `ReleaseResources`), with exit code 4. Every later
failure, on any thread, does nothing. A save that throws is recorded, never
rethrown or retried. From another thread the save is handed to the UI thread,
with a bounded wait. Once a failure is claimed, the end does not depend on
anything else succeeding: a log write that throws is skipped, the shutdown runs
in a `finally`, and the exit runs even if releasing a resource throws.

An unobserved task is only recorded: .NET does not end the process for it.
There is no restart and no telemetry.

**A crash loop** (F16, #10). The failure record (`failures.txt` in the data root, times only) keeps the last ten
failures. When the start finds three that each came within a minute of their start, within the last half hour
(`CrashLoop`), Noto does not start again by itself: it says so, names the data folder and asks whether to start
anyway. A start at sign-in (`--login`) ends without a message.

### Logging

`RollingFileLog` (#7) writes one JSON object per line to `logs\noto-<started>.log`
in the data root.

- **What it can record is fixed by its types.** It implements typed events
  (`IStorageLog`) and has no method that takes free text:
  - a failure is an `ExceptionSummary`: its type chain and HResult, never its
    message or stack trace;
  - a location is a `DataRootPath`: relative to the data root, or
    `<outside>`, never absolute;
  - a migration is its version number;
  - a setting is its declared name — a family member by its family, never
    its scope — and never its value; a declared name is identifier
    characters only, checked when the key is declared.

  `DiagnosticsContractTests` fails if any event takes a parameter of another
  type, so a `string` cannot be added back.
- **Bounded.** A file is closed before it passes 1 MiB, and the newest 10 are
  kept.
- **Never the reason Noto fails.** A write that cannot happen is dropped. The
  logs folder is created by the log, not by startup.
- **When it starts.** It exists before the database and settings, so their
  failures reach it.
- **Level.** It runs at `Information` until settings are read, then follows
  `diagnostics.log-level`, which also applies when it changes.
- **Separate from `Trace`.** The `Trace` lines (`Noto.Instance`, `Noto.Tray`,
  …) are a different channel: the runtime validation harness reads them.

---

## Performance budgets

From principle 3. These are enforced, not aspirational. The numbers below are the v0.1 budgets, set from measurement;
where one differs from this document's first draft, the reason and the measurements are in
[quality-gates.md](quality-gates.md).

| Budget | Target | How it is held |
| ------ | ------ | -------------- |
| Start | hotkey registered ≤ 350 ms warm; folder list drawn ≤ 1 s p90; first start after an install ≤ 4 s | no EF Core (ADR-003); settings read once; one window |
| Sidebar open | < 100 ms, hotkey to in front | the window is kept and shown again, not rebuilt |
| Search | < 100 ms p90 at 10,000 notes | FTS5 (ADR-018), debounced input |
| Idle CPU | < 0.1% | event-driven; no polling; scoped hooks only |
| Idle memory | < 150 MB working set | after 5 s hidden Noto trims its working set (`ProcessMemory.Trim`); no full note cache |
| Window follow | no visible lag | contextual notes (M6), not built: coalesced to ~16ms; hidden during drag |

---

## Testing strategy

```
  Noto.Core.Tests             fast, no OS      the bulk of the tests
    markdown parsing, titles, ordering
    command results, settings keys
    architecture boundary tests
    (context resolution, binding matching
     and visibility rules arrive with M6)

  Noto.Infrastructure.Tests   real SQLite      correctness of data
    migrations, every upgrade path
    FTS5 sync and search
    backup / restore round trip

  Noto.Windows.Tests          desktop session  narrow, slow, few
    window positioning
    DPI arithmetic
    hotkey registration

  Manual                      documented       anything visual
    mixed-DPI multi-monitor
    monitor disconnect
    Win10 22H2 and Win11 24H2
```

The mixed-DPI multi-monitor case is mandatory, not optional: research
identified it as the dominant recurring defect theme in comparable software.

---

## Open questions

| Question | Resolved by |
| -------- | ----------- |
| Does WinUI 3 survive the validation gate? | **Resolved 2026-09-14:** yes (ADR-001) |
| Markdown renderer choice | **Resolved:** none. Noto parses a SideNotes-sized subset itself (`Noto.Core.Markdown`, ADR-017) and styles a `RichEditBox` |
| Where the visibility policy lives when several bindings match at once | M6 (contextual notes) |
| Attachment storage layout on disk | **Resolved:** `attachments\<ULID>.<type>` beside the database, referred to from the note's text (ADR-019 §4); backup and export carry them (ADR-020) |

# Data Model

**Status:** Current for schema v6. `NotePresentations` and `ContextBindings` are designs, not built.
**Last updated:** 2026-11-30 (audited against `main`; the SQL below is the shipped schema)
**Decisions:** [ADR-002](../decisions/ADR-002-local-first-storage.md),
[ADR-003](../decisions/ADR-003-sqlite-data-access.md),
[ADR-004](../decisions/ADR-004-markdown-content.md),
[ADR-006](../decisions/ADR-006-window-binding-identity.md)


> **Implementation note, updated 2026-11-30.** The database is at **schema version 6**
> (`PRAGMA user_version`; the migrations are `src/Noto.Infrastructure/Storage/Migrations/SchemaV1.cs` to
> `SchemaV6.cs`). The live tables are **Folders, Notes, Tags, NoteTags, Settings**, and the FTS5 index
> **NotesFts**. A test asserts that `Attachments`, `NotePresentations` and `ContextBindings` do not exist, so the
> schema cannot drift ahead of the code.
>
> | Version | What it did |
> | ------- | ----------- |
> | 1 (#8) | Folders, Notes, Tags, NoteTags, Settings |
> | 2 | `Notes.Title` removed (an existing title was kept as a heading in the content); `Folders.IsPinned` and `DeletedAt` added |
> | 3 | Triggers refuse an active note without a folder (I7); any such note was moved to the recycle bin |
> | 4 (#17) | `NotesFts`, an external-content FTS5 index on `Content`, and the triggers that keep it exact (ADR-018) |
> | 5 | `Notes.Mode`: `Markdown` (every note already there), `Code` or `PlainText` |
> | 6 (#242) | `Folders.NoteSort`: `Manual` (every folder already there), `Name`, `Created` or `Modified` |
>
> The differences from the first sketch, all deliberate:
>
> - **Identifiers are ULIDs stored as `TEXT`**, not `INTEGER PRIMARY KEY`
>   ([ADR-012](../decisions/ADR-012-entity-identifiers.md)).
> - **The colour columns are `ColorKey`**, a palette key, never a hex value.
> - **`Folders` has no `ParentId`.** Folders are flat, matching SideNotes
>   (parity row C3).
> - **`Notes` has no `Title`** (migration 2). Parity row B16 states the title
>   is the first line of the content and there is "no separate title field". A
>   stored title is a second source of truth that diverges. Existing titles were
>   preserved into the content as headings, never discarded.
> - **`Notes` has no `IsArchived` or `IsLocked`.** Neither was ever created: archiving was rejected (design §5) and
>   per-note locking is not built.
> - **There is no `Attachments` table.** A picture is a file beside the database, and the note's own text refers to
>   it (ADR-019 §4).
> - **`Folders` has `IsPinned` and `DeletedAt`** (migration 2), required by
>   parity rows C8 and C11.
>
> Migration 2 also established two runner capabilities: a pre-migration safety
> copy for migrations that transform user data, and per-migration control of
> foreign key enforcement. The second is not optional — rebuilding `Notes` with
> enforcement on silently empties `NoteTags`, measured.

---

## Principle

ADR-002 makes the on-disk format a **public contract**. A user's notes must
outlive the application. That imposes three rules:

1. content is markdown source text, never a rendered or proprietary form
2. the schema is documented, and changing it is a breaking change requiring a
   migration
3. **only the minimal model actually required.** The initial project direction
   listed eleven candidate entities; this model has three entity tables
   (Folders, Notes, Tags) plus one join table, one FTS5 virtual table, and one settings table.

Entities are added when a feature needs them, not in anticipation.

---

## Entities

```
  Folder ──< Note ──< NoteTag >── Tag        built
              │
              └── pictures: files beside the database, named in the
                  note's text (ADR-019); no table

  designed, not built:
  Note ──< NotePresentation   (floating windows; contextual at M6)
  Note ──< ContextBinding     (M6)
```

A checklist item is a line of the note's markdown (`- [ ]`), not a row.

A note owns its content and organization. It does **not** own how it is shown —
`NotePresentation` references it (ADR-009).

Deliberately absent from the MVP model:

| Candidate | Why not |
| --------- | ------- |
| `Workspace` | One implicit workspace. A second organizing level with no demonstrated need (principle 9). |
| `ApplicationProfile` | Collapsed into `ContextBinding`. A separate profile table adds a join and buys nothing until per-application *settings* exist. |
| `Shortcut` | Keybindings are settings, not relational data. |
| `Reminder` | Not in the MVP, and reminders drift toward task management (principle 1). |

---

## Schema

### Notes

```sql
CREATE TABLE Notes (
    Id         TEXT    PRIMARY KEY NOT NULL,       -- ULID
    FolderId   TEXT    NULL REFERENCES Folders (Id) ON DELETE SET NULL,
    Content    TEXT    NOT NULL DEFAULT '',        -- markdown source
    ColorKey   TEXT    NULL,                       -- palette key, not a hex value
    IsPinned   INTEGER NOT NULL DEFAULT 0 CHECK (IsPinned IN (0, 1)),
    IsFolded   INTEGER NOT NULL DEFAULT 0 CHECK (IsFolded IN (0, 1)),
    SortOrder  REAL    NOT NULL DEFAULT 0,
    CreatedAt  TEXT    NOT NULL,                   -- ISO-8601 UTC
    UpdatedAt  TEXT    NOT NULL,
    DeletedAt  TEXT    NULL,                       -- soft delete; recycle bin
    Mode       TEXT    NOT NULL DEFAULT 'Markdown' -- v5: Markdown | Code | PlainText
) STRICT;

CREATE INDEX IX_Notes_Folder  ON Notes (FolderId, SortOrder) WHERE DeletedAt IS NULL;
CREATE INDEX IX_Notes_Updated ON Notes (UpdatedAt)           WHERE DeletedAt IS NULL;
CREATE INDEX IX_Notes_Deleted ON Notes (DeletedAt)           WHERE DeletedAt IS NOT NULL;
```

Two `BEFORE` triggers (`Notes_ActiveNoteNeedsFolder_Insert` and `_Update`, migration 3) abort any write that leaves an
active note without a folder: `FolderId` is `NULL` only for a note in the recycle bin.

Notes worth recording:

- **`ColorKey` stores a palette key, not a hex value.** Hex values do not survive a
  theme change and cannot adapt to dark mode.
- **`SortOrder` is `REAL`, not `INTEGER`.** Reordering by drag then only needs
  to rewrite one row — the new value is the midpoint of its neighbours —
  instead of renumbering the list. Renormalise when the gap gets too small.
- **`DeletedAt` is a soft delete.** Every competitor has a recycle bin, and for
  a product whose data cannot be recovered from a server, hard deletion on a
  keystroke is unacceptable.
- **There is no `Title` column.** The title is the first line of `Content` (`NoteTitle`), computed, never stored.
- **`Mode`** is the note's editing mode (v5): `Markdown` live-styles the text, `Code` and `PlainText` do not.
  It is a column, so a backup and an export carry it.
- Timestamps are **ISO-8601 UTC text**. SQLite has no date type; text sorts
  correctly and stays readable when a user inspects the database directly,
  which ADR-002 invites them to do.

### Folders

```sql
CREATE TABLE Folders (
    Id          TEXT    PRIMARY KEY NOT NULL,      -- ULID
    Name        TEXT    NOT NULL,
    ColorKey    TEXT    NULL,
    SortOrder   REAL    NOT NULL DEFAULT 0,
    IsCollapsed INTEGER NOT NULL DEFAULT 0 CHECK (IsCollapsed IN (0, 1)),
    CreatedAt   TEXT    NOT NULL,
    UpdatedAt   TEXT    NOT NULL,
    IsPinned    INTEGER NOT NULL DEFAULT 0 CHECK (IsPinned IN (0, 1)),   -- v2
    DeletedAt   TEXT    NULL,                                            -- v2
    NoteSort    TEXT    NOT NULL DEFAULT 'Manual'                        -- v6
) STRICT;

CREATE INDEX IX_Folders_SortOrder ON Folders (SortOrder);
CREATE INDEX IX_Folders_Deleted   ON Folders (DeletedAt) WHERE DeletedAt IS NOT NULL;
```

**Folders are flat: there is no `ParentId`.** Names are not unique.

`NoteSort` is how the folder's notes are listed (#242): `Manual` keeps the order the user made (`Notes.SortOrder`);
`Name`, `Created` and `Modified` order them by title, creation or last change. Pinned notes stay first in every sort.
The sort is applied to the list after it is read (`NoteSorts.Apply`) and never rewrites `SortOrder`, so Manual brings
the user's own order back.

The feature inventory found no sub-folder capability documented anywhere across
45 tips, 18 articles and 40+ release notes — INFERRED flat, from documentation
absence. Noto matches it for parity. **Deeper nesting is not a parity
requirement and must not be added speculatively** (principle 9).

A `ParentId` was in the first sketch and was left out of migration 1: adding one later is a migration, whereas an
unused hierarchy column invites code that half-supports it.

### Tags

```sql
CREATE TABLE Tags (
    Id        TEXT NOT NULL PRIMARY KEY,           -- ULID
    Name      TEXT NOT NULL COLLATE NOCASE,
    ColorKey  TEXT NULL,
    CreatedAt TEXT NOT NULL
) STRICT;

CREATE UNIQUE INDEX UX_Tags_Name ON Tags (Name COLLATE NOCASE);

CREATE TABLE NoteTags (
    NoteId TEXT NOT NULL REFERENCES Notes (Id) ON DELETE CASCADE,
    TagId  TEXT NOT NULL REFERENCES Tags  (Id) ON DELETE CASCADE,
    PRIMARY KEY (NoteId, TagId)
) STRICT;

CREATE INDEX IX_NoteTags_Tag ON NoteTags (TagId);
```

The `NOCASE` unique index prevents `work` and `Work` becoming separate tags,
which is a papercut every tagging system eventually has to fix.

Noto has **both folders and tags** in its engine. Research found SideNotes has folders only
and Noticky tags only; neither has both, and the combination is nearly free. The engine has the tag commands and
queries (`Noto.UseCases.Tags`); no window offers tags yet.

### Pictures (no `Attachments` table)

The `Attachments` table of the first sketch was **never created**, and a test says so. A picture is a file in
`attachments\`, named by Noto (`<ULID>.<type>`), and the note's own markdown refers to it: `![name](attachments/<ULID>.<type>)`
(ADR-019 §4). The note's text is the only record of which note uses which picture.

**Files live on disk, not in the database.** A blob column would bloat the
database, slow backup, and make the store harder to inspect.

The generated name is a security boundary: a filename arriving from a drag-and-drop is untrusted input and must never
reach the file system (principle 10). Noto accepts a file by its bytes, not its name, and refuses one over 25 MB.
Deleting a note does not delete its pictures. Once per start, off the UI thread, a file Noto named that no note
refers to (binned notes included) and that is older than seven days is removed (`AttachmentStore.Sweep`).

### Context bindings — **M6, not in the initial schema**

> This table is **not created by migration 001**. Contextual notes are M6,
> after SideNotes parity and hardening, and it arrives in the migration that
> introduces them.
>
> It is documented here because the shape matters to ADR-009: context binding
> is a *presentation concern that needs queryable fields*, which is why it gets
> real columns rather than living in `NotePresentations.State` JSON. Recording
> that now costs nothing and prevents the wrong choice later.

Design per ADR-005 and ADR-006, both held at **Proposed**:

```sql
CREATE TABLE ContextBindings (
    Id              INTEGER PRIMARY KEY,
    NoteId          INTEGER NOT NULL REFERENCES Notes(Id) ON DELETE CASCADE,

    Kind            TEXT    NOT NULL,   -- 'application' | 'window'
                                        -- 'document' | 'url' reserved

    -- fingerprint (ADR-006), ranked by trustworthiness
    AppIdentity     TEXT    NOT NULL,   -- AUMID if packaged, else exe path
    WindowClass     TEXT    NULL,       -- strong signal
    TitleSignature  TEXT    NULL,       -- weak; normalised; disambiguation only

    -- presentation
    Behavior        TEXT    NOT NULL DEFAULT 'show-hide',
    Position        TEXT    NULL,       -- JSON; relative placement

    LastMatchedAt   TEXT    NULL,       -- drives the detached state
    CreatedAt       TEXT    NOT NULL
);

CREATE INDEX IX_Bindings_App  ON ContextBindings(AppIdentity);
CREATE INDEX IX_Bindings_Note ON ContextBindings(NoteId);
```

The three fingerprint columns exist as **separate columns, not a serialised
blob**, because matching queries filter on `AppIdentity` and that must be
indexed. Their ranking is ADR-006's, and it is the whole design:

```
  AppIdentity     ####################  required, strong
  WindowClass     ##############        strong
  TitleSignature  #####                 weak, never used alone
```

`LastMatchedAt` is what lets the UI distinguish *attached* from *detached*
without probing the OS.

`Kind` is `application` only in the MVP. `window` arrives in v0.6; `document`
and `url` are reserved and unimplemented — the column accepts them so that
adding the finer ladder rungs does not require a schema migration.

### Note presentations — **not built**

> This table is **not created**; the design is kept for floating notes and M6 (ADR-009).

**A note is not a window** (ADR-009). Presentation is a separate concern that
references a note, never a property of it.

```sql
CREATE TABLE NotePresentations (
    Id         INTEGER PRIMARY KEY,
    NoteId     INTEGER NOT NULL REFERENCES Notes(Id) ON DELETE CASCADE,
    Kind       TEXT    NOT NULL,   -- 'floating' | 'contextual' (M6) | ...
    State      TEXT    NOT NULL,   -- JSON; shape defined per kind
    CreatedAt  TEXT    NOT NULL,
    UpdatedAt  TEXT    NOT NULL
);

CREATE INDEX IX_Presentations_Note ON NotePresentations(NoteId);
CREATE INDEX IX_Presentations_Kind ON NotePresentations(Kind);
```

This replaces the earlier `FloatingWindows` table, which was keyed on `NoteId`
and therefore encoded "a note has at most one floating state" — the model
ADR-009 exists to reject.

Three deliberate choices:

- **No `UNIQUE(NoteId, Kind)`.** The same note floating on two monitors is a
  legitimate thing to want.
- **`State` is JSON.** Each kind has a different shape, presentation state is
  read by exactly one component, and it is never queried across kinds. Contrast
  `ContextBindings`, where `AppIdentity` *is* queried and so *is* a column.
- **The sidebar is not stored here.** Every note is in the sidebar; that is not
  a presentation record. Its position is `Notes.SortOrder`, which is
  organization, not presentation.

For `Kind = 'floating'`, `State` carries:

```json
{
  "x": 120, "y": 340, "width": 300, "height": 400,
  "monitorId": "\\.\DISPLAY1",
  "opacity": 1.0,
  "alwaysOnTop": true,
  "locked": false,
  "clickThrough": false
}
```

`monitorId` is a device path so a note returns to the screen it was on. When
that monitor is absent the note is repositioned onto the primary display —
**never restored off-screen**, which is the classic failure of this feature and
is a required test case.

### Full-text search

Migration 4 (#17, ADR-018) added an external-content FTS5 index over the note text, per ADR-003:

```sql
CREATE VIRTUAL TABLE NotesFts USING fts5(
    Content,
    content = 'Notes',
    content_rowid = 'rowid',
    tokenize = 'unicode61 remove_diacritics 2'
);
```

The index holds `Content` only. There is no `Title` column to index: the title is the first line of the content, so a
search finds it there. Synchronised by triggers so the index cannot drift from the content:

```sql
CREATE TRIGGER Notes_Fts_Insert AFTER INSERT ON Notes BEGIN
  INSERT INTO NotesFts (rowid, Content) VALUES (new.rowid, new.Content);
END;

CREATE TRIGGER Notes_Fts_Delete AFTER DELETE ON Notes BEGIN
  INSERT INTO NotesFts (NotesFts, rowid, Content) VALUES ('delete', old.rowid, old.Content);
END;

CREATE TRIGGER Notes_Fts_Update AFTER UPDATE OF Content ON Notes BEGIN
  INSERT INTO NotesFts (NotesFts, rowid, Content) VALUES ('delete', old.rowid, old.Content);
  INSERT INTO NotesFts (rowid, Content) VALUES (new.rowid, new.Content);
END;
```

The migration ends with a `rebuild`, so the notes already there are indexed.

> **`MATCH` takes a query language, not a literal string.** Unsanitised user
> input crashes on an apostrophe. All search input is escaped before it reaches
> `MATCH`, and this has a dedicated test (ADR-003).

Because content is stored as markdown source (ADR-004), FTS5 indexes it
directly with no extraction step.

### Settings and schema version

```sql
CREATE TABLE Settings (
    Key   TEXT PRIMARY KEY,
    Value TEXT NOT NULL
);
```

Schema version uses `PRAGMA user_version`, not a table — it is the SQLite-native
mechanism and is available before any table is read.

**There is no `Default` column, and there will not be one.** A setting's default
lives on its `SettingKey<T>` in `Noto.Core`, and **absence of a row *is* the
default** — a key nobody has changed simply has no row. A column would be a
second source of truth for the same value, and the two would diverge the first
time a default changed between versions. Resetting a setting is deleting its
row; there is no sentinel value.

Implemented by #9 (PR #65). Four states, kept distinct because they have
different causes:

```
  missing   no row                     -> default, silent, normal
  corrupt   text is not the key's type -> default, logged, ROW UNTOUCHED
  invalid   parses, breaks the rule    -> default, logged, ROW UNTOUCHED
  unknown   key no SettingKey declares -> ignored, PRESERVED, never deleted
```

**Unknown keys are never deleted.** A newer Noto's settings must survive an
older one opening the same database — the same concern that gives
`StorageFailure.SchemaTooNew` its existence. Values are stored in
invariant-culture text, so a database written under one locale reads correctly
under another.

**The key is the extension point.** `Key TEXT PRIMARY KEY` accepts a composed
name such as `workspace.width::<monitor>`, which is how #16 stores a
per-monitor width without a schema change and without Core learning what a
monitor is.

**Key families** (#16 slice 3). A composed name is a member of a *declared*
family — a `SettingKeyFamily<T>` registered in `SettingKeys.Families`, whose
members are `prefix::scope` and share the family's type, default and validity
rule. A setting is known only if it is a declared static key or a member of a
declared family:

```
  row name                          treated as
  workspace.edge                    static key                     -> materialised
  workspace.width::<monitor id>     member of a declared family    -> materialised
  workspace.width::                 no scope: not a member         -> unknown, preserved
  anything.else::x                  no declared family             -> unknown, preserved
```

`::` is reserved as the separator: no static key name and no family prefix may
contain it, so a static key can never be read as a family member. A corrupt or
invalid member follows the rules above — default, logged, row untouched.

**Presence.** `Read` returns the default for a missing, corrupt or invalid
row alike. A caller that must know whether a usable value is stored — a
fallback chain — uses `TryRead`, which is `true` only for a row that parsed and
passed validation. The two always agree on the value; there is no sentinel.

**Notification.** `SettingChanged` is raised once after every successful
write, including a write of the value already stored — it means "persisted",
not "different" — and never after a rejected or failed one.

**Current keys** (2026-11-30): 45 static keys and one family, all declared in `SettingKeys.cs` (`SettingKeys.All`
and `SettingKeys.Families`), in these groups:

```
  activation.*     the six global chords, each .enabled and .binding (hotkey, new-note, clipboard-note,
                   search, change-side, keep-open); hot-side.enabled, drag-reveal.enabled,
                   open-bar.mode, open-bar-drop.enabled
  workspace.*      edge, width, escape, hide-on-deactivation, single-click-open, open-last-folder,
                   recent-folders; the family workspace.width::<monitor>   (ADR-007 §4)
  appearance.*     theme, note-font, note-size, line-height, paragraph-spacing, note-color-style
  editor.*         format-toolbar (legacy, read only), format-toolbar-placement, file-links, paste-code-block, checked-tasks-to-bottom
  importing.*      picture, text-file, recycle-files
  backup.*         automatic, frequency, folder
  notes.*          new-placement, new-mode, ask-folder, recent-move-folders
  onboarding.welcome, diagnostics.log-level
```

**A validity rule can be a grammar.** `activation.hotkey.binding` is valid
exactly when it parses as a `HotkeyChord` (#16 slice 4; grammar in ADR-007
§4), so a stored `Ctrl+Hyper+Q` is *invalid* in the table above: it reads as
the default `Ctrl+Alt+Win+Space`, is reported, and its row is left untouched.
A write of a malformed binding is rejected and writes nothing.

---

## Storage layout

```
  %LOCALAPPDATA%\Noto\
  ├── noto.db                 SQLite: notes, folders, tags, settings, the search index
  ├── noto.db-wal             write-ahead log
  ├── noto.db-shm             shared memory
  ├── noto-premigration-v<n>-<stamp>.db   the copy taken before a data migration
  ├── attachments\
  │   └── <ULID>.<type>       images, named by Noto; referred to only from note text (ADR-019)
  ├── backups\
  │   ├── auto-<stamp>.notobackup             the automatic backups, the newest seven, unless a
  │   │                                       backup folder was chosen (Settings > Data; #233)
  │   └── before-restore-<stamp>.notobackup   what was there before a restore (ADR-020)
  ├── failures.txt            the times of Noto's last failures, for the crash-loop check
  └── logs\
      └── noto-<stamp>-<seq>.log   never contains note content
```

A restore in progress also uses `restore-staging\` and `restore-pending.json` under the root, and removes both
when it is applied or abandoned (ADR-020 §3).

`%LOCALAPPDATA%` rather than `%APPDATA%`: roaming profiles must not attempt to
replicate a live SQLite database.

> **WAL and file sync do not mix.** If a user places this folder inside a
> OneDrive or Dropbox tree, the sync client can corrupt the database by copying
> `-wal` and `-shm` out from under SQLite. This is a known hazard, it is the
> reason ADR-002 requires testing before any sync feature ships, and it is why
> **a backup's database is a snapshot through SQLite's backup API** (ADR-020) rather than a copy of the live files.

---

## Migrations

Hand-written and versioned (ADR-003):

```
  open database
  read PRAGMA user_version              -> n
  for each migration m where m > n:
      BEGIN TRANSACTION
        apply m
        PRAGMA user_version = m
      COMMIT
```

Rules, binding:

1. **Migrations are append-only.** A shipped migration is never edited.
2. **Every migration is tested as an upgrade**, not only against an empty
   database. A migration that works on a fresh install and corrupts an existing
   one is the worst bug this product can have.
3. **Back up before migrating.** A migration that transforms user data takes a
   snapshot beside the database first (`MigrationSafetyCopy`); a failed migration
   rolls back and keeps the old database.
4. **Never leave a half-migrated database.** Roll back and keep the old one.
5. SQLite cannot drop or alter a column in place — such changes require an
   explicit table rebuild, written out and reviewed.

---

## Export

ADR-002 requires that Noto never be the only thing that can read a user's
notes. ADR-020 decides it: an export is a folder of Markdown, each note's source
**byte for byte**, one directory per folder, the images a note refers to beside
it so its references resolve unchanged, and `noto-export.json` for what Markdown
cannot carry (order, pins, folds, colours). Front matter is not written: it would
change the note's text, and the text is the truth (ADR-004).

```
  Noto export <yyyy-MM-dd HHmm>/
  ├── noto-export.json
  └── <folder>/
      ├── <note title>.md
      └── attachments/<ULID>.<type>
```

A full **backup** (`*.notobackup`) is a different thing: one archive of the
database snapshot and every image, hashed, restored only as a whole (ADR-020).

---

## Open questions

| Question | Needed by |
| -------- | --------- |
| Attachment size limit, and behavior when exceeded | **Resolved:** 25 MB, refused with a notice (ADR-019 §4) |
| Whether `Position` JSON should become typed columns once window binding lands | v0.6 |
| Automatic backups and their retention (parity I8) | **Resolved (v0.2, F15):** the newest seven kept; the folder is a setting (#233) |
| Whether `ColorKey` palette keys need to be user-extensible | **Resolved:** no. Six fixed keys, `note1` to `note6`; a theme decides what they look like (ADR-011) |

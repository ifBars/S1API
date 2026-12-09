# Game update tracking

`Track Game Updates` (`.github/workflows/game-update-watch.yml`) turns new Schedule I
builds into **one porting issue per game version**. Every `0.4.8fN` build on any
watched archive branch belongs to the single `0.4.8` issue. A new f-bump never
opens a new issue. It updates the existing one and adds a comment.

The workflow calls the shared
[`ifBars/s1-game-update-watcher`](https://github.com/ifBars/s1-game-update-watcher)
action at `@v1`, which S1DedicatedServers uses too. Engine fixes and tests live
there; this repo keeps only the config. Project name, markers and wording come
from the config (`project`, `marker_prefix`, `legacy_marker_prefix`,
`other_changes_hint`). The watcher's tests include S1API's suite, run against a
copy of this config (`tests/fixtures/s1api.json` there), so update that copy when
a config change affects them. It is static triage: it shows what in S1API probably needs to change, never whether S1API
works on a build.

## Lifecycle of a version issue

1. **First build of a version** (for example `0.4.8f3` on `alternate-beta`): the
   issue *Game update 0.4.8: N likely breaking, M to review (latest 0.4.8f3 on
   alternate-beta)* is opened with the labels `game update` and, when 🔴 items
   exist, `game update: breaking`. Builds that arrive together before the first
   run all go into the new issue's body and build table, without separate comments.
2. **Each later build** (`0.4.8f4`, `f5`, ...): the watcher
   - posts a comment with that build's own report (the archive change since the
     previous revision), analysed against the port branch `feat/game-0.4.8-port`
     when it exists, so it shows what the f-bump breaks in the port in progress;
   - rewrites the issue body with the refreshed whole-version report and the build
     table, and updates the title;
   - **reopens** a closed issue only when the new build has 🔴 items
     (`reopen_on_breaking`). Otherwise a closed issue stays closed and still gets
     the comment.
3. **First build of the version on `alternate`** (the default game branch): the
   issue body shows that the stable S1API release is due and keeps that reminder
   from then on. When the issue already exists, that build's comment says so too.
   When the issue is created with that build, there is no comment; the reminder is
   only in the body.

Archive commits that aren't version updates join the running version. They get a
comment only when they touch S1API.

### What survives a rewrite

The body is regenerated on every build. Two things are carried over:

- **Ticked checklist items.** An item stays ticked as long as its text is
  unchanged.
- **Port notes:** everything between the `s1api-game-update-notes` markers.
  Notes are never cut. If they are too long for the body to fit, the watcher skips
  the update and asks for them to be shortened; the build is retried on the next run.

The watcher re-reads the issue just before rewriting it, so edits made while it
analyses the archive are kept.

Anything else you edit in the body is replaced. Put discussion in comments.
Don't remove the hidden `s1api-game-update` and `-state` markers. If the state
marker is lost, the watcher stops with an error instead of reposting every build.

## Reading a report

The body compares the **whole version**, from the last build of the previous
version (for example `0.4.7f12`) to the newest build. It analyses the shipped S1API
line for that archive branch (`mod_ref`: `stable` for `alternate`, `beta` for
`alternate-beta`). That makes it a map of the porting scope. It does not shrink as
the port progresses. Each build's comment is the incremental view.

| Severity | Meaning |
|---|---|
| 🔴 Likely needs S1API changes | A member S1API patches, reflects on or references directly was removed or changed, a new overload makes a name-only Harmony target or reflection lookup ambiguous, or a used type is gone. |
| 🟠 Needs review | A patched type changed elsewhere, or a changed member's name appears as a string or member access in a file using the type. |
| 🟡 Referenced, low risk | A used type changed, but not in members S1API is known to use. |

The usage index understands S1API's conventions:

- type **and namespace** aliases for both runtimes (`using S1Persistence =
  ScheduleOne.Persistence;` then `S1Persistence.LoadManager`, and the
  `Il2CppScheduleOne` twins);
- Harmony attributes, `___field` injections, typed `AccessTools`/`GetMethod`
  lookups and `nameof`. A Harmony target that lists parameter types (any
  `typeof(...)` after the member name, generic ones included) selects one
  overload, so a new overload does not make it 🔴;
- by-name `ReflectionUtils.Try{Get,Set}[Static]FieldOrProperty(obj, "name")`
  calls (`by_name_reflection_calls`). The receiver's type isn't known statically,
  so these count as uses of every type the file references. They are what the
  compiler cannot catch: on 0.4.8 they flagged `AvatarObject._name` and
  `DialogueHandler.Database`.

Not covered: method bodies, assets, and IL2CPP-only behaviour. The 0.4.8
identical-code-folding crashes are an example. The checklist keeps a manual step
for them.

Large versions get compacted to fit GitHub's 65 536-character limit. The
uncompacted issue and per-build reports are uploaded as the `game-update-reports`
workflow artifact.

## Configuration (`.github/game-update-watch.json`)

| Key | Purpose |
|---|---|
| `branches.<name>.baseline` | Last archive revision accounted for on that branch. History is replayed from here, so missed schedules lose nothing. |
| `branches.<name>.mod_ref` | S1API branch the whole-version report analyses. |
| `branches.<name>.channel` | `default` marks the live game branch (release reminder); `beta` otherwise. |
| `port_branch` | Port branch pattern; `{series}` becomes the version. Linked in the issue together with its PR, and used for per-build comments when it exists. |
| `mod_sources` | Source folders to index. |
| `by_name_reflection_calls` | Helper names whose first string argument is a member name. |
| `trusted_authors` | Only issues and comments by these accounts are treated as the watcher's own. |
| `labels`, `breaking_label`, `reopen_on_breaking` | Issue labelling and reopening. |
| `focus_areas` | Subsystems with manual checks added to the report when their files change. |
| `checklist` | The issue's checklist; `{series}` and `{port_branch}` are substituted. |

Advance a baseline in a reviewed PR once its versions are accounted for. Don't
advance it to silence an uninvestigated build. Advancing never closes or
duplicates an issue: the version issue is found by its marker.

## Running it

The schedule runs daily on the default branch. Manual dispatch defaults to a dry
run, which writes nothing and leaves its output in the step summary and artifact:

- `branch` limits the run to one archive branch;
- `from_revision` (dry run, needs `branch`) replays from an older revision,
  inclusive, as if no issue existed;
- `mod_ref` (dry run) analyses another S1API branch, for example to preview the
  port branch against the whole version;
- `refresh` re-renders existing version issues against current S1API source
  without commenting. It doesn't record new builds or open issues; the next
  normal run does that. It can't be combined with `from_revision`.

Locally, from the repo root with an authenticated `gh` CLI and a checkout of the
watcher repo next to this one:

```sh
GH_REPO=ifBars/S1API WATCH_DRY_RUN=true WATCH_REPORT_DIR=game-update-reports \
  python ../s1-game-update-watcher/src/game_update_watch.py
```

The tracking job runs only for scheduled and manual runs of `ifBars/S1API`.

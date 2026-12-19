# Contributing
Welcome, and thanks for your interest in S1API! 😊
Please read this through before you start. It'll save both of us time in review.

## Important
- Read [CODING_STANDARDS.md](CODING_STANDARDS.md) before contributing.
- Don't change the GitHub Actions workflows unless that's what the PR is about and we've discussed it.
  PRs with malicious changes will be closed and the author banned from the project.
- Using AI tools is fine. You're still responsible for the result: read the diff, run the
  builds and tests, and only claim what you actually checked. [AGENTS.md](AGENTS.md)
  (also loaded through `CLAUDE.md`) has the guidance agents should follow in this repo.

## Before Opening a Pull Request

Bug fixes, features and API improvements need a GitHub issue opened **before**
the pull request, even if you already have a fix ready. The issue records the
problem or request independently of the proposed implementation.

1. Search [existing issues](https://github.com/ifBars/S1API/issues) and open pull
   requests first. Reuse an issue that already tracks the same thing.
2. If there's no matching issue, open a
   [bug report](https://github.com/ifBars/S1API/issues/new?template=bug_report.yml)
   or [feature request](https://github.com/ifBars/S1API/issues/new?template=feature_request.yml).
   For bugs, include reproduction steps, expected and actual behavior, versions,
   and whether it happens on Mono, IL2CPP or both. For requests, explain what
   you're trying to do and what's missing today.
3. Comment on the issue with your intended approach so others can coordinate. For a
   larger API or behavior change, sketch the public shape there. You don't need to
   wait for sign-off, but early feedback can save a rework.
4. Link the issue in the PR description. Use `Fixes #123` when the PR fully
   resolves it, or `Refs #123` when it only covers part of it.

A PR description doesn't replace an issue. PRs without a linked issue will be asked
to add one before review continues. Keep unrelated bugs or requests in separate
issues and PRs.

Typo, formatting and documentation-only changes that don't alter API behavior can
skip the issue; explain that in the PR's linked issue section.

## Prerequisites
S1API is for mod developers of all experience levels, but contributing game-facing
changes assumes you're comfortable modding Schedule I on both the IL2CPP (default)
and Mono (`alternate`) branches. If you're new to Schedule I modding, start with the
[Schedule I Modding Wiki](https://s1modding.github.io/docs/moddevs/) and build a mod
first.

You'll need:

1. The [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).
2. Working MelonLoader installs of the IL2CPP and Mono game branches.
3. Both installs configured in `local.build.props` (see below).

## How to Build the Project
1. Clone the project: `git clone https://github.com/ifBars/S1API.git`
2. Copy `example.build.props` to `local.build.props` in the repository root. It's git-ignored; don't commit it.
3. Update the paths in `local.build.props` for your system.
   - I keep two copies of Schedule I (one per branch) so I can test both builds without switching. One copy works too, it's just more hassle 😊
4. Restore, build and test each runtime, **one after the other**:

   ```powershell
   dotnet restore S1API.sln -p:Configuration=MonoMelon
   dotnet build S1API.sln -c MonoMelon --no-restore -p:AutomateLocalDeployment=false
   dotnet test S1API.Tests/S1API.Tests.csproj -c MonoMelon --no-restore --no-build

   dotnet restore S1API.sln -p:Configuration=Il2CppMelon
   dotnet build S1API.sln -c Il2CppMelon --no-restore -p:AutomateLocalDeployment=false
   dotnet test S1API.Tests/S1API.Tests.csproj -c Il2CppMelon --no-restore --no-build
   ```

   Both configurations write the same `obj/project.assets.json`, so don't reuse one
   runtime's restore for the other's `--no-restore` build. `NETSDK1005` means you
   need to restore the configuration you're building.

| Build Type    | Description                                    |
|---------------|------------------------------------------------|
| Il2CppMelon   | MelonLoader for IL2CPP (default game branch)   |
| MonoMelon     | MelonLoader for Mono (`alternate` branch)      |

## Testing Your Change
`S1API.Tests/` is the only test suite committed to the repository. Add focused
tests for the public contract you changed, including the old behavior that has to
keep working.

Some things can't be checked in the test host: Unity lifecycle, save/load, UI,
rendering, networking and most native interaction. For those, test in game on
**both** runtimes (and with two players for multiplayer behavior). Keep smoke mods,
launchers, saves, logs and screenshots local (nothing under `tests/Smoke/` gets
committed) and describe what you ran and what you saw in the PR.

Common IL2CPP-only failures are listed in [AGENTS.md](AGENTS.md#dual-runtime-pitfalls).
Mono passing doesn't mean IL2CPP works.

## Writing the Pull Request
Target `stable` for normal fixes and features. Only target `beta` for work that
depends on a Schedule I game beta. Game-version ports go through a
`feat/game-X.Y.Z-port` branch tracked by the automatic *Game update X.Y.Z* issue;
see [GAME_UPDATES.md](.github/GAME_UPDATES.md).

Fill in every section of the PR template:

- **Linked issue** and the contributor checklist.
- **Summary**: the modder-facing outcome and the native/runtime seam you used.
- **Compatibility**: changed public/protected members and durable IDs, and whether
  source, binary, behavior, save and network compatibility are unchanged. If nothing
  changes, say so.
- **Validation**: Mono and IL2CPP separately, with build, test and in-game results.
  Keep "it builds", "tests pass" and "I saw it work in game" distinct.
- **Documentation**: XML docs, DocFX pages or samples you changed.

Keep the PR focused on one problem. Write commits as Conventional Commits with a
scope, e.g. `fix(vehicles): retry a type whose add threw`.

## What CI Checks
The required `documentation` job:

- runs the Mono contract test suite;
- requires at least 80% public API documentation coverage;
- runs Microsoft ApiCompat against the target branch's assembly;
- compares existing consumer source contracts (nullable annotations, parameter
  names, optional defaults, `params`), and fails new public signatures that expose
  native game types.

New members are fine. For an intentional source contract change, explain the impact
and migration for existing mods in the PR. The failed job summary gives an
`/approve-source-break` command; only a standalone PR comment from ifBars with that
command accepts it. A new head commit or a changed report needs fresh approval.

After the documentation workflow finishes, GitHub Actions posts one maintainer
review comment on the PR. It groups findings into **Contributor action**,
**Maintainer cleanup** and **Review in context**, with links to the reviewed commit.
A flagged line is a prompt to look, not proof of a bug.

For logging, the review step only **fails** on two patterns it can recognize in
changed code: a direct console call at the top of a `MonoBehaviour`
`Update`/`FixedUpdate`/`LateUpdate`, and more than three straight-line informational
calls at the start of `OnInitializeMelon` or `OnApplicationEarlyStart`. Other
ungated `Msg` calls only appear as **Maintainer cleanup** in the comment. The wider
logging budget is review guidance rather than an automated limit: keep ordinary
MelonLoader output to one startup line where possible and three at most across a
run, use `Log.Debug` for routine detail, and report an ongoing failure once instead
of every frame.

## How Reviews Work
I review against the issue and the native game code on both runtimes. Expect me to
check:

- that the public surface stays in S1API wrappers and existing mods keep working;
- defaults, null handling, and behavior after save reloads or in co-op;
- IL2CPP-specific problems (casts, folded or inlined native methods, delegates);
- that the tests and in-game evidence actually cover what the PR claims;
- that the diff stays focused, with useful comments and a quiet console.

Real problems come back as **Changes requested** with the file, line and a concrete
scenario. Small cleanup (a redundant comment, an extra log line) I may just fix
myself with a follow-up commit on your branch, so please leave "Allow edits by
maintainers" enabled.

When you address feedback:

- Push follow-up commits instead of force-pushing, so the review history stays intact.
- Reply to each comment with what you did and the commit, or why you think it doesn't
  apply. Disagreeing is fine; just back it up.
- Re-run your validation for anything the change affects.

## Tracking Work & Issues
[GitHub issues](https://github.com/ifBars/S1API/issues) are the source of truth for
bugs and requests. Keep reproduction details, scope decisions and related PR links on
the issue so the work stays easy to follow across releases. Release and hotfix flow
is in [VERSIONING.md](VERSIONING.md).

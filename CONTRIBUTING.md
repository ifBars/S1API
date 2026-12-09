# Contributing
Welcome potential contributor! 
I appreciate your interest in this project.
Please read over the below in full to help you get started and set expectations 😊

## Important!!!
- Please thoroughly read over [CODING_STANDARDS.md](CODING_STANDARDS.md) before contributing.
- Do **NOT** alter my GitHub actions unless you have a good reason. 
  I will close your PR and ban you from the project if malicious intent is found.

## Before Opening a Pull Request

Bug fixes, feature requests, and API improvements must have a GitHub issue
opened **before** the pull request, even if you already have a fix ready. The
issue records the problem or request independently of the proposed implementation.

1. Search [existing issues](https://github.com/ifBars/S1API/issues) and open pull
   requests first. Reuse an issue that already tracks the same problem rather
   than opening a duplicate.
2. If there is no matching issue, open a
   [bug report](https://github.com/ifBars/S1API/issues/new?template=bug_report.yml)
   or [feature request](https://github.com/ifBars/S1API/issues/new?template=feature_request.yml).
   For bugs, include reproduction steps, expected and actual behavior, affected
   versions, and the Mono or IL2CPP runtime. For requests, explain the use case
   and what is missing today.
3. Comment on the issue with your intended approach before starting work so
   contributors can coordinate. Discuss substantial API or behavior changes
   with a maintainer before implementing them.
4. Link the issue in the PR description. Use `Fixes #123` when the PR fully
   resolves it, or `Refs #123` when it only addresses part of the work.

A PR description does not replace an issue. Bug-fix and feature PRs without a
linked issue will be asked to add one before review proceeds. Keep unrelated
bugs or requests in separate issues and focused PRs.

Typo corrections, formatting, and documentation-only changes that do not alter
API behavior may be submitted without an issue; explain that exception in the
PR's linked issue section. Maintainers may approve other exceptions explicitly.

## Prerequisites
S1API is available to mod developers of all experience levels, but contributing
game-facing changes assumes working familiarity with Schedule I mod development
across both the public IL2CPP and alternate Mono branches. If you are new to
Schedule I modding, start with the
[Schedule I Modding Wiki](https://s1modding.github.io/docs/moddevs/) and build a
mod before proposing game-facing changes to S1API.

Before building S1API:

1. Install the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).
2. Prepare working MelonLoader environments for the public IL2CPP and alternate
   Mono branches.
3. Configure both environments in `local.build.props` using
   `example.build.props` as the template.

## How to Build the Project
1. Clone the project using `git clone https://github.com/ifBars/S1API.git`
2. Copy the `example.build.props` file to a new file named `local.build.props`. This file located in the base repository directory.
3. Update all properties in `local.build.props` to proper paths for your local system.
   - Personally, I have two copies of Schedule I locally. This way I can test all four builds independently. 
     You can swap between just one if you switch. It will just be a bit more of a hassle 😊.
4. Restore, build, and test each runtime with the matching configuration:

   ```powershell
   dotnet restore S1API.sln -p:Configuration=MonoMelon
   dotnet build S1API.sln -c MonoMelon --no-restore -p:AutomateLocalDeployment=false
   dotnet test S1API.Tests/S1API.Tests.csproj -c MonoMelon --no-restore --no-build

   dotnet restore S1API.sln -p:Configuration=Il2CppMelon
   dotnet build S1API.sln -c Il2CppMelon --no-restore -p:AutomateLocalDeployment=false
   dotnet test S1API.Tests/S1API.Tests.csproj -c Il2CppMelon --no-restore --no-build
   ```

   `MonoMelon` and `Il2CppMelon` have different restore graphs. Do not reuse one
   runtime's restore output for the other runtime's `--no-restore` build.

`S1API.Tests/` is the repository's committed test suite. Keep game-facing smoke
mods, launchers, harnesses, disposable saves or installs, logs, screenshots, and
other runtime evidence local; do not commit anything under `tests/Smoke/`.
Summarize the smoke scenario and results in the pull request instead.

## PR Preparations

The required `documentation` job checks existing consumer signatures against the Mono assembly baseline used by ApiCompat. It reports changes to nullable reference types, including generic arguments, and differences in parameter names, optional defaults, and `params` modifiers. New members are allowed. Some signature changes are safe for particular callers, so the report shows both signatures for review. Overload resolution and runtime behavior still need focused consumer tests.

For an intentional source contract change, explain the impact on existing mods and their migration in the PR. The failed job summary gives an `/approve-source-break` command. Only a standalone PR comment from ifBars with that exact command accepts the reported changes. Rerun the failed job after approval. A new head commit or changed comparison report needs fresh approval. The exception applies only to this comparison. The existing binary compatibility, build, and test checks still run.

Verify your changes will successfully build for all **two** build configurations prior to PR please.

GitHub Actions maintains one review comment per PR after the documentation workflow finishes. It groups changes that need contributor action, minor maintainer cleanup, and questions that need a reviewer. Links point to the reviewed head. A source match is a prompt to inspect the code. Compile results, game-host results, and the contributor's evidence remain distinct.

Keep ordinary MelonLoader output to one startup message where possible and three at most across an S1API run. Use default-off debug for discovery and routine successes. A warning per save load is fine. Report a continuing failure in a short retry or frame loop once. Check Unity's Player.log and the MelonLoader console separately. CI compares changed call sites under both build symbols. It blocks direct frame-by-frame console calls it recognizes and four straight-line informational calls in a recognized startup path. Runtime frequency across callbacks still needs review.

New public signatures exposing native game types fail the Mono assembly check. The comment also flags relevant changes for human review of wrapper identity, compatibility, API restrictions, lifecycle ownership, fallback behavior, performance, tests, and scope. Keep stable save/network IDs and mod-author capabilities. Trivial forwarders can use existing compile gates. Match live checks to the reported behavior on each affected runtime.
Ultimately, this just saves you time and gets your changes into the API faster.

| Build Type    | Description                                    |
|---------------|------------------------------------------------|
| Il2CppMelon   | MelonLoader for Il2Cpp (base game) builds      |
| MonoMelon     | MelonLoader for Mono (alternate branch) builds |

## Proper Contributing Channels
Target regular-game pull requests at `stable` and game-beta pull requests at
`beta`. For release and hotfix preparation, follow [VERSIONING.md](VERSIONING.md).
Game-update ports go through a `feat/game-X.Y.Z-port` branch tracked by the
automatic *Game update X.Y.Z* issue; see [GAME_UPDATES.md](.github/GAME_UPDATES.md).

## Tracking Work & Issues
[GitHub issues](https://github.com/ifBars/S1API/issues) are the source of truth
for bugs and requests. Keep reproduction details, scope decisions, and related
PR links on the issue so the work remains easy to track across releases.

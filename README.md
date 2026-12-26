# AI Workspace Manager for VS Code

[![CI](https://github.com/I-Synergy/AIWorkspaceManager/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/I-Synergy/AIWorkspaceManager/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/I-Synergy/AIWorkspaceManager)](https://github.com/I-Synergy/AIWorkspaceManager/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

[![VS Marketplace](https://vsmarketplacebadges.dev/version-short/I-Synergy.aiworkspacemanager.svg)](https://marketplace.visualstudio.com/items?itemName=I-Synergy.aiworkspacemanager)
[![Installs](https://vsmarketplacebadges.dev/installs-short/I-Synergy.aiworkspacemanager.svg)](https://marketplace.visualstudio.com/items?itemName=I-Synergy.aiworkspacemanager)
[![Downloads](https://vsmarketplacebadges.dev/downloads-short/I-Synergy.aiworkspacemanager.svg)](https://marketplace.visualstudio.com/items?itemName=I-Synergy.aiworkspacemanager)
[![Rating](https://vsmarketplacebadges.dev/rating-short/I-Synergy.aiworkspacemanager.svg)](https://marketplace.visualstudio.com/items?itemName=I-Synergy.aiworkspacemanager)

[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=I-Synergy_AIWorkspaceManager&metric=alert_status)](https://sonarcloud.io/dashboard?id=I-Synergy_AIWorkspaceManager)
[![Bugs](https://sonarcloud.io/api/project_badges/measure?project=I-Synergy_AIWorkspaceManager&metric=bugs)](https://sonarcloud.io/dashboard?id=I-Synergy_AIWorkspaceManager)
[![Code Smells](https://sonarcloud.io/api/project_badges/measure?project=I-Synergy_AIWorkspaceManager&metric=code_smells)](https://sonarcloud.io/dashboard?id=I-Synergy_AIWorkspaceManager)
[![Vulnerabilities](https://sonarcloud.io/api/project_badges/measure?project=I-Synergy_AIWorkspaceManager&metric=vulnerabilities)](https://sonarcloud.io/dashboard?id=I-Synergy_AIWorkspaceManager)
[![Security Rating](https://sonarcloud.io/api/project_badges/measure?project=I-Synergy_AIWorkspaceManager&metric=security_rating)](https://sonarcloud.io/dashboard?id=I-Synergy_AIWorkspaceManager)
[![Maintainability Rating](https://sonarcloud.io/api/project_badges/measure?project=I-Synergy_AIWorkspaceManager&metric=sqale_rating)](https://sonarcloud.io/dashboard?id=I-Synergy_AIWorkspaceManager)


A full-page manager for the skills, agents, instructions and prompts each repository installs. The
catalog comes from [I-Synergy/AI](https://github.com/I-Synergy/AI),
[github/awesome-copilot](https://github.com/github/awesome-copilot) and
[dotnet/maui-labs](https://github.com/dotnet/maui-labs); see
[Sources](#sources). It ships the per-repository resolver, so a repository
installs **only** what it selected, and updates are a diff against a pinned
revision rather than a re-clone.

## The problems this solves

Copilot, Claude Code and other skills-standard agents only follow the skills, agents,
instructions and prompts that are present in the repository. Getting that content there by
hand is where teams lose time:

- **All-or-nothing adoption.** Cloning a template brings every skill and agent,
  including the ones a project will never use. There is no per-repository
  selection, and no dependency closure when you do select.
- **Silent drift.** Installed files get edited in place. A later template update
  either overwrites that work or is skipped; nobody can tell which files are
  template-owned, which the project changed, or which are stale.
- **No provenance.** It is hard to answer where an item came from, which revision
  it was installed from, its licence, or whether upstream has moved.
- **Sources do not compose.** The template catalog, `awesome-copilot`, the two
  MAUI Labs sources and `aspire-skills` overlap; duplicates, name collisions and
  missing requirements surface only after install.
- **Setup is manual.** A new repository needs the resolver, vocabulary,
  `AGENTS.md`, Copilot instructions, Claude settings, project folders and the
  `.claude` / `.github` / `.agents` links — often by running several scripts.
- **Updates are risky.** Without a lock and content hashes, an update is a
  re-clone that can delete local changes, and removal has no explicit boundary.

AI Workspace Manager makes a repository's selection a first-class, reviewable thing: one
catalog over all sources, a per-repository selection, a lock with content
hashes, and updates that are a diff against a pinned revision.

| Problem | What the extension does |
|---|---|
| Choosing what to install | Browse all sources, filter, bulk-select, and apply presets with dependencies resolved |
| Keeping it current | Compares the pinned ref with the source's release tags and offers a one-click upgrade to the newest release |
| Protecting local work | `local-modified` / `upstream-changed` / `conflict` states; nothing is overwritten without an explicit choice |
| Knowing what is installed | Installed view grouped by health, with provenance, path, licence and install mode |
| Setting up a repository | First activation writes the resolver, vocabulary, `AGENTS.md`, Copilot/Claude configuration, project folders and platform links |
| Removing safely | Removing edits the selection; files leave disk only through an explicit prune |
| Working without a manifest | An implicit starter resolves the repository's own tree or the template, so Browse and Installed work immediately |

## What it does

| Surface | What it does |
|---|---|
| **Browse** | The whole catalog: search, filter by kind / source / state, detail pane with provenance. Tick rows that are not installed yet (already-installed rows are disabled — manage those in Installed) for a bulk install that works across filters, or install everything the current filter matches |
| **Installed** | What this repo has, grouped by state — needs attention first — and then by source, so it is clear which repository each item came from. Search and filter by kind / source / health (in sync, needs attention, not materialised), tick rows to remove several at once, plus sync, per-item **lock** (freeze edited content so update and sync never overwrite it), remove and prune for deselected leftovers |
| **Updates** | Items whose catalog content moved upstream, with the four states (unchanged / upstream-changed / modified here / conflict) and *update all safe* — each section grouped by source — plus search and kind / source / ready-vs-conflict filters, and a banner when the pinned ref is older than the source's newest release tag |
| **Presets** | Named selections that compose: adding one keeps every other preset and anything picked individually, and each card says exactly how many items it would add. Fourteen domain presets, alphabetical (Architecture, Aspire, Books & writing, Design, Devops, .NET Core / MAUI / Web & Blazor / WinUI / WPF, Review, Security), with **Tools** at 13, **Minimal** at 14 and **Everything** last; drawing on all four repositories, dependencies resolved |
| **Settings** | Resolver status, project name/intention, **AI clients** (Claude Code default; Copilot and other skills-standard agents opt-in), sources table (repo / ref / release / resolve / licence / hooks), maintenance actions, and a **Report** block with the per-file result of the last setup or sync (created / merged / unchanged / conflicts kept / error) and the mirror report |

Plus a status-bar-style launcher view in the Explorer with a drift badge, and
command-palette entries: Open, Select Skills and Agents, Check for Updates,
Sync Selection.

## Sources

The skills, agents, instructions and prompts are not written into this extension. They
live in five open-source repositories, and a project installs the ones it
selects, pinned to a revision:

| Source id | Repository | Licence | What it provides |
|---|---|---|---|
| `template` | [I-Synergy/AI](https://github.com/I-Synergy/AI) | MIT | The skill, agent, instruction, prompt, plugin and hook catalog this extension is built around, plus the resolver (`.ai/scripts/`), vocabulary (`.ai/catalog/`) and schemas that the `tooling/` snapshot vendors |
| `i-synergy-framework` | [I-Synergy/I-Synergy.Framework](https://github.com/I-Synergy/I-Synergy.Framework) | MIT | The `isynergy-framework-*` skills for the framework's libraries, from that repository's `skills/` folder. Ranks directly after `template` |
| `awesome-copilot` | [github/awesome-copilot](https://github.com/github/awesome-copilot) | MIT | Community-contributed instructions, agents, skills and configurations for GitHub Copilot, offered as a built-in third-party source |
| `aspire-skills` | [microsoft/aspire-skills](https://github.com/microsoft/aspire-skills) | MIT | Official Aspire skills for initializing, wiring, orchestrating, monitoring and deploying distributed apps |
| `dotnet-maui` | [dotnet/maui-labs](https://github.com/dotnet/maui-labs) | MIT | MAUI app, desktop-backend and native-binding skills from that repository's `dotnet-maui` plugin, plus its agents and instructions |
| `dotnet-maui-tooling` | [dotnet/maui-labs](https://github.com/dotnet/maui-labs) | MIT | DevFlow, workload and binding-tooling skills from that repository's `dotnet-maui-tooling` plugin |

Setup writes all six sources into `.ai/ai.json`, so the origin of every item is
reviewable in a diff:

```jsonc
"sources": {
  "template":   { "repo": "I-Synergy/AI",           "ref": "main", "resolve": "remote" },
  "i-synergy-framework": { "repo": "I-Synergy/I-Synergy.Framework", "ref": "main", "resolve": "remote", "license": "MIT",
                   "paths": {
                     "skill": ["skills"],
                     "agent": [], "instruction": [], "prompt": [], "plugin": [], "hook": []
                   } },
  "aspire-skills": { "repo": "microsoft/aspire-skills", "ref": "main", "resolve": "remote", "license": "MIT" },
  "awesome-copilot": { "repo": "github/awesome-copilot", "ref": "main", "resolve": "remote", "license": "MIT" },
  "dotnet-maui": { "repo": "dotnet/maui-labs", "ref": "main", "resolve": "remote", "license": "MIT",
                   "paths": {
                     "skill":       ["plugins/dotnet-maui/skills"],
                     "agent":       [".github/agents"],
                     "instruction": [".github/instructions"],
                     "plugin": [], "hook": []
                   } },
  "dotnet-maui-tooling": { "repo": "dotnet/maui-labs", "ref": "main", "resolve": "remote", "license": "MIT",
                   "paths": {
                     "skill": ["plugins/dotnet-maui-tooling/skills"],
                     "agent": [], "instruction": [], "plugin": [], "hook": []
                   } }
}
```

Most sources keep each kind at `skills/`, `agents/` or `instructions/` at the
repository root. `paths` exists for a repository like MAUI Labs that nests its
items: every listed directory is read, an empty list disables that kind, and the
Browse detail pane shows the real `sourcePath` (for example
`plugins/dotnet-maui/skills/maui-performance`).

Prompts are read from `prompts/` (`.prompt.md`, or plain `.md`) and installed
under `.ai/prompts/`. The prompt links are conditional: `.claude/commands` and
`.github/prompts` point at `.ai/prompts/` only while that folder holds at least one
file. A project with no installed prompts gets neither link. The Copilot harness
does not load prompt files, so skills are the portable format. Browse and Installed
show that as a tooltip on the Prompts kind.

Instructions are not linked. Copilot reads `.github/instructions/` (a folder link).
Claude Code reads path-scoped rules only from `.claude/rules/`, so the extension
writes one regular file per instruction, `.claude/rules/{name}.instructions.md`,
with `applyTo` mapped to `paths:` (no `paths:` for `**`/`**/*`). These copies are
generated and carry a marker comment. A hand-written file with the same name is
reported as a conflict and never overwritten, and generated files are removed only
when their source is gone or Claude is disabled. The legacy `.claude/instructions`
link is removed.

Hooks run shell commands, so a source must opt in with `"allowHooks": true` in
`.ai/ai.json` before one can be installed. A hook item is
`.ai/hooks/<name>/hooks.json`, but Copilot only loads `.github/hooks/*.json` at
the top level, so the adapter links one file per hook to
`.github/hooks/<name>.json` rather than linking the folder. Claude Code reads
hooks from `.claude/settings.json`, which setup merges from the template (see
[Settings files are merged](#settings-files-are-merged)).

[I-Synergy/AI](https://github.com/I-Synergy/AI) is the upstream project: pinning
its `ref` to a release tag (for example `v1.6.0`) is what lets the Updates view
compare against newer releases — see [Requirements](#requirements). Each item
keeps its source, pinned `ref`, licence and content hash in `.ai/ai.lock.json`,
and the Browse detail pane shows the same provenance. Licence notices for the
assets bundled in the VSIX travel in [`NOTICE`](NOTICE); the catalog content
itself is MIT.

## Install

Search for **AI Workspace Manager for VS Code** in the Extensions view, or:

```bash
code --install-extension I-Synergy.aiworkspacemanager
```

Open a folder and the extension sets up `.ai/` on first activation — the
resolver, the vocabulary and the agent configuration. A brand-new project always
gets the template's supporting folders too (plans, patterns, reference, …).
Existing files are never overwritten or removed; **Add template folders** /
`catalog.py scaffold` copies only what is missing.

New projects use **Claude Code by default**. Copilot and other skills-standard
agents (`.agents/skills`, used by Codex and similar tools) are opt-in under
**Settings → Clients**; each client gets folder links over the same `.ai/`
content, and disabling one removes only its links and generated instructions
(never real project files or `.github/workflows`). The client descriptions in
Settings list what each client gets on disk.

### Your own skills and agents

A repository can keep its own committed skills or agents in a client folder, such
as `.claude/skills/my-skill/`. When a client's skills or agents folder is a real
directory with content, the extension does not replace it with a folder link. It
links each item from `.ai/skills` or `.ai/agents` next to your files:

- Your files are never moved, overwritten or removed.
- When your item has the same name as an `.ai/` item, yours wins. Only that item is
  reported as a conflict; the others are linked.
- Removing an item, or disabling the client, removes only the extension's links,
  including broken ones. Links you made yourself stay, unless one points at the
  `.ai/` item of the same name, which is exactly what the extension creates.
- `.gitignore` lists only the linked items, in a generated block, so new files of
  your own still show up in `git status`. A folder line the extension added earlier
  is removed; lines you wrote yourself are kept.

An agent is a single file. On Windows without permission to create symlinks it is
hardlinked or copied, and recorded in `.ai/tmp/platform-links.json` so a later sync
still recognises it.

A folder that is absent, empty or already a link gets one link for the whole
folder, as before. A project that still runs `sync-platforms.py` from a hook
reports a conflict for a mixed folder until that script follows the same rules.

### Settings files are merged

Setup never overwrites a project's `.vscode/settings.json`, `.vscode/tasks.json`
or `.claude/settings.json`. It creates each file when it is missing and otherwise
merges the template's copy into it, using the template's fragments in
`.ai/reference/templates/vscode/` and `.ai/reference/templates/merge-rules.json`:

- Missing keys are added. Objects merge key by key, so a project's
  `terminal.integrated.env.windows` keeps its own variables and gains the MSBuild ones.
- The pinned Copilot keys take the template's value. The comment the project wrote on
  that line is kept, so it can describe an old value.
- Any other conflicting value keeps the project's value and is reported as a conflict.
- Tasks merge by `label`: an existing label is kept unchanged.
- `.claude/settings.json`: the legacy hook commands are removed, template hooks are
  added unless already present, and `permissions` lists are unioned. Other project hooks
  and values are kept.
- Comments, trailing commas and formatting survive, because the merge edits the text
  rather than re-serialising the file. Invalid JSON (including duplicate keys) is never
  written; the file is reported as an error.

When the template ref has no merge fragments (an older template), the `.vscode` step is
skipped. The template's own `.vscode` files are never copied. The outcome per file
(created, merged with the added and pinned keys, unchanged, conflicts kept, or error)
appears in the setup toast, in the Settings **Report** block, and in the output channel.

### Sync conflicts

Sync reports `CONFLICT` and exits non-zero when an adapter or generated path holds real
content: an item of your own with the same name as an `.ai/` item (see
[Your own skills and agents](#your-own-skills-and-agents)), a real directory where an
instructions or prompts link belongs, a hand-written file where a generated
rule belongs, or real content at a retired path (`.claude/instructions`, or a prompt
adapter while `.ai/prompts` is empty). Nothing there is deleted. The Settings **Report**
block lists the generated rules and the retired links it changed or found.

## Screenshots

![AI Workspace Manager — Browse, Installed, Updates, Presets and Settings](images/screenshots/tabs.gif)

| Browse | Installed |
|---|---|
| ![Browse](images/screenshots/browse.png) | ![Installed](images/screenshots/installed.png) |
| **Updates** | **Presets** |
| ![Updates](images/screenshots/updates.png) | ![Presets](images/screenshots/presets.png) |
| **Settings** | |
| ![Settings](images/screenshots/settings.png) | |

## Design decisions

- **One implementation: the .NET sidecar.** Every list the webview renders
  comes from one sidecar request. The TypeScript host holds no resolution
  logic, so it cannot drift from what CI enforces (`sync --check`,
  `index --verify`). The bundled core is the resolver the VSIX runs.
- **Loud about cost.** The resolver exists because 530 installed skills is
  noise. Presets are recommended, `Everything` is never the default but never hidden,
  and the delta on every card says exactly how many items it would add.
- **Nothing destructive by default.** Removing edits `.ai/ai.json` only; files
  leave disk only through an explicit Prune, which says so on the button. Prune
  deletes every lock-recorded item not in the current selection, so run it
  deliberately. The current resolver preserves lock entries for kinds it does
  not know; an older client does not, so upgrade before pruning a project that
  uses newer kinds such as prompts.
- **The core owns the resolver; the project owns everything else.**
  Setup writes the vocabulary under `.ai/catalog/`, the agent configuration and
  any template-owned scripts the pinned template still ships, recording
  provenance in `.ai/tooling.json`. A file the template
  no longer ships is filled from the extension's bundled copy. Template files
  are refreshed only on an explicit update-to-release; a file the project
  created, or a template file edited after install, is never overwritten by a
  later update. The supporting `.ai/` folders are created for a new project and
  never overwritten or pruned afterwards; `scaffold` only fills in missing
  files.
- **State is two small JSON files.** `.ai/ai.json` is the selection;
  `.ai/ai.lock.json` records what was materialised (id, ref, hash, path, mode).
  Per-item marker files from older versions are no longer written and are
  cleaned on the next sync. The generated catalog index is a local cache under
  `.ai/tmp/`, never committed.
- **Native in every theme.** Styling uses only `--vscode-*` variables, so light,
  dark and high-contrast all work without a single hard-coded colour.

## Performance

The resolver moved from Python to the .NET sidecar. The numbers below are medians of three
interleaved paired rounds on the reference machine (Windows 11 arm64, Node 26.12.1, .NET SDK
11.0.100-rc.3, Release). The baseline is the pre-cutover `catalog.py` at commit `73f40b5`; the
synthetic workload has 1,040 catalog items and the real fixture is the repository's 10-item
parity fixture. "Sidecar" means the same operation through the real NDJSON transport.

| Workload | Python | C# in-process | C# sidecar |
|---|---:|---:|---:|
| Synthetic index | 565.8 ms | **313.1 ms** | — |
| Synthetic browse | 1,134.6 ms | **526.2 ms** | **532.0 ms** |
| Real index | 4.09 ms | **1.29 ms** | — |
| Real browse | 10.37 ms | **2.45 ms** | **2.56 ms** |

| Memory | Python | C# |
|---|---:|---:|
| Allocation per synthetic browse | 3.77 MB (proxy) | 23.82 MB (exact) |
| Retained after collection, synthetic | below noise floor | ~1.10 MB |
| Sidecar RSS, synthetic | — | 29.5 MB idle → 61.3 MB after 50 calls → 72.0 MB peak → 63.3 MB settled |
| Host `JSON.parse` for the 647 KB payload | — | 1.03 ms / +1.59 MB heap |

**Verdict: faster, but heavier.** The sidecar is 2–4× faster on the measured operations, but the
C# core allocates ~7× more per synthetic operation and the extension carries a persistent
~29 MB-idle / ~63 MB-loaded process. On the small real fixture, allocation is at parity and the
win is latency only. Cold sidecar start is ~78–80 ms, paid once per extension host. Python's
synthetic index varied by run (560–1,387 ms), so the index speedup is reported as a range
(1.8–3.4×), while browse was stable. Full method, per-round data and limitations:
[`.ai/completed/sidecar-benchmark.md`](https://github.com/I-Synergy/AIWorkspaceManager/blob/main/.ai/completed/sidecar-benchmark.md).

## Requirements

- Any folder. On first activation AI Workspace Manager sets it up from the template:
  `.ai/ai.json`, the vocabulary under `.ai/catalog/`, any template scripts the pinned source
  still ships, and the agent configuration: `AGENTS.md`,
  `.github/copilot-instructions.md` and `.gitattributes` (copied when missing), and
  `.vscode/settings.json`, `.vscode/tasks.json` and `.claude/settings.json` (merged; see
  [Settings files are merged](#settings-files-are-merged)). A brand-new project also gets the supporting folders an
  agent expects — `analysis`, `checklists`, `completed`, `patterns`, `plans`,
  `progress`, `project`, `reference` and `session-context.md` — once; an
  existing project is not re-seeded. Nothing project-owned is overwritten or
  removed; the same setup can be re-run from Settings. On an existing project, setup also
  adds any newly offered third-party source to `.ai/ai.json`, leaving the
  selection untouched.
- The .NET 11+ runtime and `dotnet` on `PATH`. The sidecar itself ships
  inside the VSIX as a framework-dependent IL build (`dist/core`) targeting `net11.0`;
  `RollForward=LatestMajor` lets the same build run on newer major runtimes.

For updates to be meaningful, the source must resolve remotely:

```jsonc
"sources": {
  "template": { "repo": "I-Synergy/AI", "ref": "v1.6.0", "resolve": "remote" }
}
```

With `"resolve": "local"` (the default) the source is the project's own tree, so
there is no upstream to compare — the Updates view explains exactly this instead
of pretending there is nothing to do.

Release detection is independent of that: `release` asks the source's repository
for its tags (`git ls-remote`, read-only, no clone) and compares them with the
pinned `ref` as semantic versions. A branch or SHA pin has nothing to compare,
so it is reported without a "newer" claim. Bumping the pin stays a manifest edit
— the banner tells you which one.

## Develop

```bash
npm install
npm run compile        # tsc --noEmit, strict
npm test               # pure-logic unit tests (node --test)
npm run test:core      # C# sidecar tests (MSTest)
npm run build:core     # dotnet publish -> dist/core (also run by vscode:prepublish)
npm run build          # esbuild: dist/extension.js, dist/web.js, dist/web.css
npm run dev            # build, then serve the real webview in a browser
```

`npm run dev` serves the actual bundle against fixtures from `tools/fixtures/`,
so the UI can be reviewed and screenshotted without VS Code:

- `http://localhost:3731/` — populated repository, dark theme
- `?theme=light` — light theme
- `?scenario=empty` — a brand-new repository, the install-everything starting point

The fixtures are generated from the real resolver (the sidecar's `getBrowse`
payload), so the screenshots show real catalog content.

## Layout

```
src/AiWorkspaceManager.VSCode.Host/      activation, panel, HostAPI (delegates to the .NET core)
src/AiWorkspaceManager.VSCode.Common/    types and the typed postMessage RPC
src/AiWorkspaceManager.VSCode.Webview/   Lit components, store, router, logic.ts (pure, unit-tested)
src/AiWorkspaceManager.*/                C# sidecar: Common, Catalog, Workspace, Core
tests/                                   C# test projects (MSTest), shared fixtures and the Node logic tests
tools/                                   dev harness: index.html, mock-api.js, dev-server.mjs, fixtures
tooling/                                 committed vocabulary snapshot the VSIX installs
scripts/                                 sync-tooling (build-time snapshot), release-needed (publish or not)
```

`src/AiWorkspaceManager.VSCode.Webview/logic.ts` holds all parsing, filtering,
grouping and delta maths and imports nothing from `vscode` or `lit`, which is
what makes it testable without an editor host — the same reason the reference
NuGet manager splits the webview from the host.

## Packaging

```bash
npm run package   # -> releases/aiworkspacemanager-<version>.vsix
```

``.vscodeignore` keeps the source and test folders out; the CI workflow asserts
the VSIX stays under 16 MB (the framework-dependent core is ~4.5 MB) so a
leaked `node_modules` cannot slip through.

## Publishing

Releases are automatic. A push to `main` runs the `Release` workflow
(`.github/workflows/release.yml`). It publishes only when something users install
changed since the last release: a file in its `SHIPPED_PATHS` list, an npm package in
the bundle or a NuGet package of the sidecar. Documents, tests, workflows and
development packages wait for the next real release (`scripts/release-needed.mjs`).
The workflow gets a version from its UTC build
number, so there is no version bump, changelog commit or release branch:

1. It derives `YYYY.1MMdd.1HHmm` (for example `2026.11030.11435`).
2. It writes that version into `package.json`, builds and tests the extension,
   and packages the `.vsix`.
3. It publishes `I-Synergy.aiworkspacemanager` to the VS Code Marketplace and to
   Open VSX, tags the build number (without a `v` prefix) and creates a GitHub
   Release with generated notes and the `.vsix`.

Pull requests run the build and tests from CI but never publish. What starts a build
is the `paths` list at the top of `.github/workflows/ci.yml`. To publish a
specific build manually, run **Actions → Release → Run workflow** and optionally
enter a build number. An existing tag is reported and skipped, so re-running a
workflow does not republish a version.

Add the `VSCE_PAT` repository secret (Marketplace → **Manage** scope for the
`I-Synergy` publisher) once; no other release setup is required.

Open VSX is fed by the same `.vsix` through GitHub trusted publishing, so no
Open VSX token is stored. The Open VSX trusted-publisher registration must name
this repository, the workflow `release.yml` and the environment `production`
(restricted to `main`); storing an `OVSX_PAT` secret or passing `--pat` would
take precedence and silently disable trusted publishing.

## Tooling snapshot

`tooling/` is the vocabulary the sidecar reads (presets, categories and the
schemas) plus `.gitignore` metadata. The resolver itself is the C# core, so there
are no Python scripts in the VSIX. The snapshot is committed, so a fresh clone
builds without a template checkout; `tooling.json` records each file's size.

- `npm run sync-tooling` — refresh it from a template checkout: `AI_TEMPLATE_ROOT`
  if set, otherwise `../../catalog/` when the extension lives inside the template
  repository. With neither, the committed snapshot is verified and used.
- `npm run sync-tooling -- --check` — verify the snapshot without writing (CI).
- `npm run sync-tooling -- --stamp` — recompute `tooling.json` after editing a
  file in place, which is how this standalone checkout updates the snapshot.

`npm run build` runs the verify path first, so an incomplete snapshot fails the
build instead of shipping a VSIX without the vocabulary.

## Icon

`images/icon.svg` is the source; `images/icon.png` (256 px) is what
`package.json` references.

Monochrome: one glyph colour on a neutral tile, no coloured background. The
geometry is Lucide's `brain-circuit` glyph, scaled into the tile — used rather
than hand-drawn because hand-drawn silhouettes kept reading as a cloud with
lines in it. Stroke width and terminal dots are tuned for the smallest place it
appears (the Extensions list, ~42 px).

Lucide is ISC licensed; the required notice travels with the extension in
`NOTICE`, which is included in the VSIX.

```bash
npx -y sharp-cli -i images/icon.svg -o images/icon.png resize 256 256
```


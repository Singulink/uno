# How this build of `custom/7` is made

`custom/7` runs alongside Uno Platform: it is Uno's `master` at a pinned commit, plus open pull requests to Uno replayed on top in a fixed order, so their fixes can be used before they are released. This folder holds everything needed to make the branch again from public inputs, and it is regenerated with each build. See [the build guide](../Custom-Uno-Build.md) for packing and using it.

- **Uno's `master`:** `a74db9743f0bd130bafe4affacf180a7db61e426`
- **Starting commit:** `e36c829f93ff31ea0f328e920e248156db977004`, the branch as the previous build left it

## What's here

- [`recipe.tsv`](recipe.tsv): every pull request commit, in the order it is applied. Columns: `step`, `pr` (the pull request in `unoplatform/uno`), `commit`, `action` and `note`. `pick` lines are cherry-picked with `-x`. `skip` lines are kept as a record: commits already on the branch from an earlier build, or the same patch as another line. `out` lines are not in this build.
- [`replay.sh`](replay.sh): runs the recipe.
- `resolutions/`: what the replay applies besides the picks.
  - `revert.patch` takes out the copies of pull requests that have been rewritten since an earlier build took them. Their current commits are picked again.
  - `merge/` and `merge.patch` resolve the merge of Uno's `master`.
  - `picks/<step>-<commit>.resolution.patch` is the whole resolved change of a pick that conflicts with the ones before it.
  - `picks/<step>-<commit>.patch` is folded into a pick after it applies: a fix that isn't a conflict, such as a compile break between two pull requests.
  - `fixups/<nn>-<name>.patch` are fixes where two pull requests meet, such as a test that one pull request's change makes wrong in the other's. Each is a commit of its own after the picks; its message, in `messages/`, names the two pull requests and the one that should carry it.
  - `housekeeping*.patch` are the branch's own commits on top.
- `messages/`: the commit messages of the replay's own commits.

## Custom patches

Changes this build carries that aren't pull requests to Uno yet. Each is cherry-picked with `-x` after the fix-ups.

- **HotDesign compatibility** (branch `dev/mikernet/hotdesign-viewextensions-compat` in `https://github.com/mikernet/uno.git`, two commits). It restores `Uno.UI.Extensions.ViewExtensions` in `Uno.UI`, because the HotDesign build the Uno.Sdk pins (2.0.1) still calls it there. It will be dropped once Uno pins a HotDesign built after the helpers moved to `Uno.UI.Extras`.
- **Bootstrapper fixes for .NET 10** (`src/Uno.Sdk/packages.json`, one commit). The `WasmBootstrap` group for `net10.0` is pinned to `10.1.2-singulink.1`: Uno.Wasm.Bootstrap 10.1.1 with unoplatform/Uno.Wasm.Bootstrap#1150, #1151 and #1152 picked (branch `custom/10.1` in `https://github.com/mikernet/Uno.Wasm.Bootstrap`). Those packages are published to the same feed as this build. It will be dropped once Uno pins a bootstrapper release that has the three fixes.

## Running it

With Git and Bash (Git Bash on Windows), from a clone of the branch's repository:

```bash
cp -R build/custom-build ../custom-build
git worktree add -b replay ../replay e36c829f93ff31ea0f328e920e248156db977004
../custom-build/replay.sh ../replay --fetch
```

`--fetch` gets Uno's `master` and the pull request commits from `https://github.com/unoplatform/uno.git`; pass another URL after it for a mirror. The replay takes a few minutes.

If a pick stops on a conflict that has no recorded resolution, resolve it by hand, stage it, and run `replay.sh <worktree> --record <step>`, then `replay.sh <worktree> --from <next step>`.

## How it's verified

Committer and author dates of the replay's own commits are fixed, so two runs give the same tree, and the same commits when run under the same Git identity. Each build is replayed twice from scratch and both results are compared before the branch moves.

The recipe can't list the commit that records it: that commit, which adds this folder, is the replay's last step.

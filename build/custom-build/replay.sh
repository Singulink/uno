#!/bin/bash
# Rebuilds this branch from its starting commit, Uno's master and the pull request commits in recipe.tsv.
# See README.md.
#
# usage: replay.sh <worktree> [--fetch [<uno-url>]] [--from <step>]
#        replay.sh <worktree> --record <step>
#   <worktree>   a clean worktree checked out on a new branch at the starting commit (the script checks)
#   --fetch      first fetch Uno's master and every pull request in the recipe from <uno-url>
#                (default https://github.com/unoplatform/uno.git), and the custom patches' branches (README.md)
#   --from N     resume at recipe step N, after a stop was resolved and recorded with --record
#   --record N   save the resolved pick at step N (resolve the conflicts by hand and stage them first) as
#                resolutions/picks/<step>-<commit>.resolution.patch, then commit the pick; resume with --from
#
# Stages:
#   1. resolutions/revert.patch: pull request copies an earlier build took that have been rewritten since come out
#      (message: messages/revert.txt).
#   2. merge Uno's master at $MASTER; conflicted files take resolutions/merge/<path>, then resolutions/merge.patch
#      applies (message: messages/merge.txt).
#   3. recipe.tsv: `git cherry-pick -x` of each `pick` line, in order (`skip` and `out` lines are records only).
#      A pick that stops takes resolutions/picks/<step>-<commit>.resolution.patch, the pick's whole resolved change.
#      resolutions/picks/<step>-<commit>.patch, if present, is folded into the pick afterwards: a fix that isn't a
#      conflict, such as a compile break between two pull requests.
#   3b. resolutions/fixups/<nn>-<name>.patch, in order: fixes where two pull requests meet, one commit each
#      (messages/fixups/<nn>-<name>.txt names the two pull requests and the one that should carry it).
#   4. the custom patches (`git cherry-pick -x` of $HOTDESIGN), then resolutions/housekeeping*.patch: the branch's own
#      commits (messages/housekeeping*.txt).
#   5. this folder is committed as build/custom-build, with a link in build/Custom-Uno-Build.md.
#   6. working tree only: files written from LF patches are checked out again, as a fresh checkout would have them.
# Dates are fixed, so two runs give the same tree, and the same commits for the same git identity.
set -u
HERE=$(cd "$(dirname "$0")" && pwd)
START=e36c829f93ff31ea0f328e920e248156db977004
MASTER=a74db9743f0bd130bafe4affacf180a7db61e426
# custom patch: Uno.UI.Extensions.ViewExtensions back in Uno.UI for the HotDesign the Uno.Sdk pins (README.md)
HOTDESIGN_URL=https://github.com/mikernet/uno.git
HOTDESIGN_BRANCH=dev/mikernet/hotdesign-viewextensions-compat
HOTDESIGN="550ce0a2a4fa7bb652ce1985a831c50e9736a9e8 8cbaed06c72143413cfe8f8bd03e2ce057a4ec68"
WT=$1; shift
FROM=1; RECORD=; FETCH=
while [ $# -gt 0 ]; do
	case $1 in
		--from) FROM=$2; shift;;
		--record) RECORD=$2; shift;;
		--fetch) FETCH=https://github.com/unoplatform/uno.git
			case ${2:-} in ""|--*) ;; *) FETCH=$2; shift;; esac;;
		*) echo "unknown argument $1"; exit 2;;
	esac
	shift
done
cd "$WT" || exit 2
[ "$(cd "$HERE" && pwd -P)" != "$(pwd -P)/build/custom-build" ] || { echo "run the script from a copy outside <worktree>"; exit 2; }
export GIT_COMMITTER_DATE="2026-12-07T12:00:00Z"
GIT="git -c rerere.enabled=false -c core.editor=true"
LOG=$(mktemp)
trap 'rm -f "$LOG"' EXIT

picks() { awk -F'\t' '$4 == "pick" { print $1 "\t" $2 "\t" $3 }' "$HERE/recipe.tsv"; }
unresolved() { git diff --name-only --diff-filter=U; }
step_file() { echo "$HERE/resolutions/picks/$1-${2:0:10}"; }

if [ -n "$FETCH" ]; then
	refs="$MASTER"
	for pr in $(picks | cut -f2 | sort -un); do refs="$refs +refs/pull/$pr/head:refs/custom-build/pr/$pr"; done
	git fetch -q --no-tags "$FETCH" $refs || { echo "fetch failed"; exit 1; }
	git fetch -q --no-tags "$HOTDESIGN_URL" "+refs/heads/$HOTDESIGN_BRANCH:refs/custom-build/hotdesign" || { echo "fetch of $HOTDESIGN_URL failed"; exit 1; }
fi
missing=$(picks | while IFS=$'\t' read -r step pr sha; do git cat-file -e "$sha^{commit}" 2>/dev/null || echo "$step #$pr $sha"; done)
git cat-file -e "$MASTER^{commit}" 2>/dev/null || missing="$missing master $MASTER"
for sha in $HOTDESIGN; do git cat-file -e "$sha^{commit}" 2>/dev/null || missing="$missing HotDesign patch $sha"; done
[ -z "$missing" ] || { echo "missing commits (run with --fetch):"; echo "$missing"; exit 2; }

if [ -n "$RECORD" ]; then
	sha=$(picks | awk -F'\t' -v s="$RECORD" '$1 == s { print $3 }')
	[ -n "$sha" ] && [ -z "$(unresolved)" ] || { echo "step $RECORD isn't a pick, or conflicts are left"; exit 2; }
	git diff --cached --binary --full-index HEAD > "$(step_file "$RECORD" "$sha").resolution.patch"
	$GIT cherry-pick --continue > /dev/null && echo "recorded step $RECORD"
	exit $?
fi

start=$(date +%s)
if [ "$FROM" = 1 ]; then
	[ "$(git rev-parse HEAD)" = "$START" ] || { echo "the worktree must start at $START"; exit 2; }
	[ -z "$(git status --porcelain)" ] || { echo "the worktree must be clean"; exit 2; }
	# 1. the rewritten copies out
	git apply --index --binary "$HERE/resolutions/revert.patch" || { echo "STOP: revert.patch didn't apply"; exit 1; }
	GIT_AUTHOR_DATE="2026-12-06T12:00:00Z" git commit -q -F "$HERE/messages/revert.txt" || exit 1
	echo "stage 1 (revert) $(git rev-parse --short HEAD)"
	# 2. the master merge
	$GIT merge --no-ff --no-commit "$MASTER" > /dev/null 2>&1
	for f in $(unresolved); do
		[ -f "$HERE/resolutions/merge/$f" ] && cp "$HERE/resolutions/merge/$f" "$f" && git add -- "$f"
	done
	[ -z "$(unresolved)" ] || { echo "STOP in the merge:"; unresolved; exit 1; }
	# a clean merge that kept both sides' copy of the same change
	git apply --index --binary "$HERE/resolutions/merge.patch" || { echo "STOP: merge.patch didn't apply"; exit 1; }
	GIT_AUTHOR_DATE="2026-12-07T12:00:01Z" git commit -q -F "$HERE/messages/merge.txt" || exit 1
	echo "stage 2 (merge) $(git rev-parse --short HEAD)"
fi
# 3. the picks
n=0
while IFS=$'\t' read -r step pr sha; do
	awk -v a="$step" -v b="$FROM" 'BEGIN { exit !(a < b) }' && continue
	n=$((n + 1))
	f=$(step_file "$step" "$sha")
	if ! $GIT cherry-pick -x "$sha" > "$LOG" 2>&1; then
		if grep -q "previous cherry-pick is now empty\|nothing to commit" "$LOG"; then
			echo "STOP at step $step (#$pr ${sha:0:10}): the pick is empty; mark it skip in recipe.tsv"; exit 1
		fi
		if [ ! -f "$f.resolution.patch" ]; then
			echo "STOP at step $step (#$pr ${sha:0:10}): resolve, stage, then replay.sh <worktree> --record $step"
			unresolved; exit 1
		fi
		git read-tree --reset -u HEAD && git apply --index --binary "$f.resolution.patch" \
			|| { echo "STOP at step $step: its resolution didn't apply"; exit 1; }
		$GIT cherry-pick --continue > /dev/null || { echo "STOP at step $step: continue failed"; exit 1; }
	fi
	if [ -f "$f.patch" ]; then
		git apply --index --binary "$f.patch" || { echo "STOP at step $step: its fix patch didn't apply"; exit 1; }
		git commit -q --amend --no-edit
	fi
done < <(picks)
# 3b. the fix-ups where two pull requests meet, one commit each
f=0
for fp in "$HERE"/resolutions/fixups/[0-9][0-9]-*.patch; do
	[ -f "$fp" ] || continue
	f=$((f + 1)); b=$(basename "$fp" .patch)
	git apply --index --binary "$fp" || { echo "STOP: fix-up $b.patch didn't apply"; exit 1; }
	GIT_AUTHOR_DATE="2026-12-07T12:00:$((10 + f))Z" git commit -q -F "$HERE/messages/fixups/$b.txt" || exit 1
done
[ $f = 0 ] || echo "stage 3b ($f fix-ups) $(git rev-parse --short HEAD)"
# 4. the custom patches, then the branch's own commits
for sha in $HOTDESIGN; do
	$GIT cherry-pick -x "$sha" > "$LOG" 2>&1 || { echo "STOP: the HotDesign patch commit $sha didn't pick"; cat "$LOG"; exit 1; }
done
echo "stage 4 (HotDesign compatibility) $(git rev-parse --short HEAD)"
k=0
for hp in "$HERE/resolutions/housekeeping.patch" "$HERE"/resolutions/housekeeping-[0-9].patch; do
	[ -f "$hp" ] || continue
	k=$((k + 1)); b=$(basename "$hp" .patch)
	git apply --index --binary "$hp" || { echo "STOP: $b.patch didn't apply"; exit 1; }
	GIT_AUTHOR_DATE="2026-12-07T12:00:0$((k + 1))Z" git commit -q -F "$HERE/messages/$b.txt" || exit 1
	echo "stage 4 ($b) $(git rev-parse --short HEAD)"
done
# 5. this folder, as the record of how the branch was made
rm -rf build/custom-build && mkdir -p build/custom-build && cp -R "$HERE/." build/custom-build/
git apply --index "$HERE/guide-link.patch" || { echo "STOP: guide-link.patch didn't apply"; exit 1; }
git add -- build/custom-build
GIT_AUTHOR_DATE="2026-12-07T12:00:0$((k + 2))Z" git commit -q -F "$HERE/messages/record.txt" || exit 1
echo "stage 5 (record) $(git rev-parse --short HEAD)"
# 6. working tree only: files written from LF patches keep LF on disk while git calls them clean, and the
#    pack's analyzers then flag them. Check them out again as a fresh checkout would.
git ls-files --eol | awk '$1 == "i/lf" && $2 == "w/lf" && $3 == "attr/text=auto" { sub(/^[^\t]*\t/, ""); print }' > "$LOG"
if [ -s "$LOG" ]; then
	tr '\n' '\0' < "$LOG" | xargs -0 rm -f && git checkout -- . && echo "stage 6 (line endings) $(wc -l < "$LOG") files checked out again"
fi
echo "replayed $n picks in $(( $(date +%s) - start )) s; head $(git rev-parse --short HEAD), tree $(git rev-parse --short HEAD^{tree})"

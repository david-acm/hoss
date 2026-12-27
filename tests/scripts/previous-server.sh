#!/usr/bin/env bash
# Builds the server this change replaces, for Hoss.WebTests' DeployOverlapShould (docs/deploy-overlap.md): its source goes to
# a git worktree, only src/Hoss.Web is built, and the last line printed is the path of its Hoss.Web.dll.
#
# Usage: bash tests/scripts/previous-server.sh <folder> [<commit>]
#   <folder>   where to put it: a new folder outside the repository, or the one an earlier run made
#   <commit>   the previous version (default: where this branch left origin/main)
# Locally: export HOSS_PREVIOUS_SERVER="$(bash tests/scripts/previous-server.sh /tmp/hoss-previous | tail -n 1)"
#          dotnet test tests/Hoss.WebTests --filter FullyQualifiedName~DeployOverlapShould
set -euo pipefail
folder="${1:?usage: previous-server.sh <folder> [<commit>]}"
folder="$(realpath -m "$folder")"
cd "$(dirname "$0")/../.."
commit="$(git rev-parse --verify "${2:-$(git merge-base origin/main HEAD)}^{commit}")"

if [ -e "$folder/.git" ]; then git -C "$folder" checkout -q --detach "$commit"
else git worktree add -q --detach "$folder" "$commit"; fi
echo "The previous version: $(git log -1 --format='%h %s' "$commit")"
dotnet build "$folder/src/Hoss.Web" -c Release --nologo -v q
dll="$folder/src/Hoss.Web/bin/Release/net10.0/Hoss.Web.dll"
[ -f "$dll" ] || { echo "previous-server: no $dll after the build" >&2; exit 1; }
echo "$dll"

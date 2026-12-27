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

echo "The previous version: $(git log -1 --format='%h %s' "$commit")"

out="$folder/src/Hoss.Web/bin/Release/net10.0"
if [ "$(cat "$out/previous-commit" 2>/dev/null)" != "$commit" ]; then   # else an earlier run, or CI's cache, has it built
  if [ -e "$folder/.git" ]; then git -C "$folder" checkout -q --detach "$commit"
  else git worktree add -q --detach "$folder" "$commit"; fi
  dotnet build "$folder/src/Hoss.Web" -c Release --nologo -v q
  echo "$commit" > "$out/previous-commit"
fi
[ -f "$out/Hoss.Web.dll" ] || { echo "previous-server: no Hoss.Web.dll in $out" >&2; exit 1; }
echo "$out/Hoss.Web.dll"

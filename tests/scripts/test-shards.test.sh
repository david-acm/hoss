#!/usr/bin/env bash
# Tests for tests/scripts/test-shards.sh (CI's E2E and Chaos shards: which classes each parallel job runs, and the
# guard that every class of a category is in exactly one shard) on a throwaway workflow and test sources. No .NET.
# Run: bash tests/scripts/test-shards.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
SHARDS="$HERE/test-shards.sh"
PASS=0; FAILED=0

# Three tagged classes (A, B in one file, C), one class of another category and one untagged class.
setup() {
  WORK="$(mktemp -d)"; SRC="$WORK/tests"
  mkdir -p "$SRC/Sub" "$SRC/bin"
  cat > "$SRC/AShould.cs" <<'CS'
namespace T;

[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class AShould(HossAppFixture app)
{
  [Fact]
  public void Work() { }
}

[Trait("Category", "E2E")]
public class BShould
{
}
CS
  cat > "$SRC/Sub/CShould.cs" <<'CS'
namespace T.Sub;

[Trait("Category", "E2E")]
// a comment between the attributes and the class
public class CShould : Base
{
  [Fact]
  [Trait("Category", "E2E")]
  public void MethodLevelTraitIsNotAClass() { }
}
CS
  cat > "$SRC/OtherShould.cs" <<'CS'
[Trait("Category", "E2EExplore")]
public class ExploreShould { }

public class UntaggedShould { }
CS
  # Build output is never a source.
  printf '[Trait("Category", "E2E")]\npublic class StaleCopyShould { }\n' > "$SRC/bin/Stale.cs"
}

# workflow <line>... : a workflow whose matrix lists the given `key: classes` lines.
workflow() {
  { echo "jobs:"; echo "  e2e:"; echo "    strategy:"; echo "      matrix:"; echo "        include:"
    local line n=0; for line in "$@"; do n=$((n+1)); echo "          - shard: $n"; echo "            $line"; done
  } > "$WORK/ci.yml"
}

run() { bash "$SHARDS" "$@" > "$WORK/log" 2>&1; echo $? > "$WORK/exit"; }
exit_is() { [ "$(cat "$WORK/exit")" = "$1" ]; }
says() { grep -q -- "$1" "$WORK/log"; }

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/log" 2>/dev/null; fi
  rm -rf "$WORK"
}

t_every_class_in_one_shard_passes() {
  setup; workflow "e2e_classes: AShould CShould" "e2e_classes: BShould"
  run check "$WORK/ci.yml" e2e_classes "$SRC" E2E
  exit_is 0 && says '3 class(es) in 2 shard(s)'
}

t_a_class_in_no_shard_fails() {
  setup; workflow "e2e_classes: AShould" "e2e_classes: BShould"
  run check "$WORK/ci.yml" e2e_classes "$SRC" E2E
  exit_is 1 && says 'CShould is in no shard'
}

t_a_class_in_two_shards_fails() {
  setup; workflow "e2e_classes: AShould BShould" "e2e_classes: BShould CShould"
  run check "$WORK/ci.yml" e2e_classes "$SRC" E2E
  exit_is 1 && says 'BShould is in 2 shards'
}

t_a_listed_class_that_does_not_exist_fails() {
  # A renamed class left in a shard would make that shard's filter select nothing.
  setup; workflow "e2e_classes: AShould BShould CShould GoneShould"
  run check "$WORK/ci.yml" e2e_classes "$SRC" E2E
  exit_is 1 && says 'GoneShould is in a shard but no class'
}

t_other_categories_and_build_output_are_not_counted() {
  setup; workflow "e2e_classes: AShould BShould CShould"
  run check "$WORK/ci.yml" e2e_classes "$SRC" E2E
  exit_is 0 && ! says 'ExploreShould' && ! says 'UntaggedShould' && ! says 'StaleCopyShould' && ! says 'MethodLevel'
}

t_only_the_given_key_is_read() {
  setup; workflow "e2e_classes: AShould BShould CShould" "chaos_classes: AShould"
  run check "$WORK/ci.yml" e2e_classes "$SRC" E2E
  exit_is 0
}

t_no_shards_fails() {
  setup; workflow "chaos_classes: AShould"
  run check "$WORK/ci.yml" e2e_classes "$SRC" E2E
  exit_is 1 && says 'no e2e_classes'
}

t_no_tagged_class_fails() {
  # A guard that finds nothing to check would pass anything.
  setup; workflow "e2e_classes: AShould"
  run check "$WORK/ci.yml" e2e_classes "$SRC" Nothing
  exit_is 1 && says 'no class tagged'
}

t_filter_selects_each_class_by_its_whole_name() {
  # The dots keep FeedbackShould from matching FeedbackInboxShould (and a class from matching a namespace).
  WORK="$(mktemp -d)"; run filter FeedbackShould PhoneFitShould
  exit_is 0 && [ "$(cat "$WORK/log")" = '(FullyQualifiedName~.FeedbackShould.|FullyQualifiedName~.PhoneFitShould.)' ]
}

t_filter_without_classes_fails() {
  WORK="$(mktemp -d)"; run filter
  exit_is 1
}

t_ci_shards_cover_every_e2e_class_once() {
  WORK="$(mktemp -d)"; run check "$ROOT/.github/workflows/ci.yml" e2e_classes "$ROOT/tests/Hoss.E2eTests" E2E
  exit_is 0
}

t_ci_shards_cover_every_chaos_class_once() {
  WORK="$(mktemp -d)"; run check "$ROOT/.github/workflows/ci.yml" chaos_classes "$ROOT/tests/Hoss.WebTests" Chaos
  exit_is 0
}

check "every class in exactly one shard passes" t_every_class_in_one_shard_passes
check "a class in no shard fails" t_a_class_in_no_shard_fails
check "a class in two shards fails" t_a_class_in_two_shards_fails
check "a listed class that does not exist fails" t_a_listed_class_that_does_not_exist_fails
check "other categories, untagged classes and build output are not counted" t_other_categories_and_build_output_are_not_counted
check "only the given key's lists are read" t_only_the_given_key_is_read
check "a workflow without the key's lists fails" t_no_shards_fails
check "a category with no tagged class fails" t_no_tagged_class_fails
check "the filter selects each class by its whole name" t_filter_selects_each_class_by_its_whole_name
check "the filter needs at least one class" t_filter_without_classes_fails
check "ci.yml's E2E shards cover every E2E class once" t_ci_shards_cover_every_e2e_class_once
check "ci.yml's Chaos shards cover every Chaos class once" t_ci_shards_cover_every_chaos_class_once

echo "test-shards.test.sh: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]

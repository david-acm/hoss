# CI's time limits: how a hang fails fast, with evidence

Prod rolls only once CI's **CI result** is green on the commit (`wait-for-ci.sh`), so CI's tail is prod's tail. CI's
median is about 5 minutes; before these limits a hang held a job until its job timeout (15-20 minutes) and left no
evidence but "The operation was canceled".

## What was measured (December 2026)

From the step timings of the last 80 successful `ci.yml` runs (PRs and main; 56 of them after the SQL Server image
cache, #150) and the three CI runs on main that held up a prod deploy:

| Step | Runs | Median | Slowest healthy | Step limit |
|---|---|---|---|---|
| Unit tests, UI component tests (bUnit) | 78 | 7-8 s | 10 s | 8 min |
| Integration tests (Build & test) | 56 | 26 s | 30 s | 8 min |
| Chaos experiments (per shard) | 162 | 121 s | 133 s (187 s in shard 2 since `DeployOverlapShould`) | 10 min |
| E2E tests (per shard) | 162 | 156 s | 233 s | 10 min |
| Deploy smoke scripts | 56 | 18 s | 28 s | 8 min (its own waits give up at 3 min each) |
| Install Chromium OS dependencies (apt) | 228 | 16 s | 71 s (p90 36 s) | 3 × 150 s, see below |

**The hangs:** all three red prod deploys of 2026-12-14 were a CI job held until its job timeout: `Chaos (2)` twice
(CI runs 313 and 317, 20 min) and `Deploy smoke scripts` once (CI run 299, 15 min). In all three the job was waiting
for the SQL Server image from `mcr.microsoft.com`: run 313 logged Testcontainers looking up `mcr.microsoft.com` at
16:14:05 and nothing more until the cancel at 16:33:24 (a `docker pull` still running among the orphan processes);
run 317 got the image after 19 minutes (16:35:02 → 16:54:03) and was cancelled 11 s into its tests; run 299's
`docker pull` stalled after its first layer (15:25:45) until the cancel at 15:39:24. The SQL Server image cache (#150,
merged the same day, after those runs) took mcr.microsoft.com out of the test jobs, and no run since has hung. The
limits below are for the next, different hang.

**The apt tail:** 10 of 228 `Install Chromium OS dependencies` steps took 4.4-13 min (262-780 s); the healthy ones
were never above 71 s. In the slow ones `apt-get update` took 5 s and the rest was downloading ~36 MB (10 new
packages, 20 upgrades) from `azure.archive.ubuntu.com` at ~115 kB/s.

**The E2E shards outgrew the limit (2026-12-21):** the E2E suite grew from the 156 s median per shard above to up to 552 s
per shard on main (test steps of runs 819, 825, 829: shard 1 512-552 s, shard 2 369-525 s, shard 3 466-527 s; ~25 min
of tests in all, ~29 min with #352), so a slower PR had no room left: #352's pacing (bidding waits for the deal plus a 1 s pause) took shard
1 to 613 s in run 50894984113 and the step limit killed it (shards 2 and 3: 559 s and 565 s; every test that ran
passed). The limit stays at 10 min; the suite went from three shards to four, balanced on each class's measured time
(main ~340 s of tests a shard, ~435 s with #352's pacing). When a shard nears ~500 s again, rebalance or add a shard
rather than raise the limit: the limit is what makes a hang fail in minutes.

**And again (2026-12-27):** shard 4 took 460-597 s in that day's runs and was killed twice at 613 s: once with every test
that ran passing, once while a failed test ran again. Five shards now, ~340-365 s of tests each.

## The limits

- **`--blame-hang-timeout 5m --blame-hang-dump-type mini`** on every `dotnet test` in CI and on the live browser smoke.
  When no test starts or finishes for 5 minutes (about 8 times the longest single test, 36 s, and room for a collection
  fixture starting its SQL Server container), VSTest writes a mini dump of the test host and its child processes
  (`*_hangdump.dmp`, with `Sequence_*.xml`, the tests in the order they ran) into the step's `--results-directory`,
  kills the host and prints the test that was running. Read a dump with `dotnet-dump analyze <file>` then
  `clrstack -all` (or `pstacks`).
- **`tests/scripts/test-retry.sh` never retries an aborted run** (a hang, or a test host that crashed): the step fails
  with `::error title=Test hang::` naming the test that was running, and a "Test hang" section in the job summary.
  Tests that failed before the hang are not retried either: a passing rerun of them would have turned the hang into
  a green step with a warning. A rerun that hangs is reported the same way.
- **Step `timeout-minutes`** = the 5-minute hang timeout + the step's slowest healthy run, rounded up, + 1-2 minutes
  for the dump and a retry of a failed test. So the hang timeout always fires first and leaves its dump; the step
  limit stops anything the blame collector can't see (the build of a test project, a step stuck outside a test). The
  job timeouts (15-20 min) stay as the outer bound.
- **Where the evidence is:** Build & test and the Chaos shards upload `hang-dumps-<job>-<run id>` on failure; the E2E
  shards' and the live smoke's dumps are in their `test-results/` artifact (always uploaded).
- **Chromium's OS packages** (`.github/actions/chromium`, used by the E2E shards and the live smoke):
  `.github/scripts/chromium-deps.sh` runs Playwright's own `install-deps chromium` (so the package list always matches
  the Playwright version) with apt's downloads seeded from `actions/cache` (the `.deb` files apt fetched last time,
  keyed by the runner image and the Playwright version, saved by E2E shard 1), so a hit downloads only what changed
  since. Each attempt is time-boxed at 150 s (twice the slowest healthy run) and retried up to 3 times (a retry
  resumes apt's partial downloads; an interrupted dpkg is finished first), with apt's stall timeout lowered to 30 s:
  at worst ~8 minutes and a clear `::error::`, instead of 13 minutes of silence. Tested by
  `tests/scripts/chromium-deps.test.sh`.
  Not chosen: the Playwright container image (`mcr.microsoft.com/playwright/dotnet`). It would pull a ~2 GB image from
  mcr.microsoft.com on every E2E shard, the registry behind all three hangs above, and Testcontainers inside a job
  container needs the Docker socket and a host override to reach the SQL Server container: more moving parts for the
  same result.

`tests/scripts/test-retry.test.sh` fails when a `dotnet test` step in `ci.yml` or `deploy-azure.yml` lacks a step
`timeout-minutes` or the hang timeout. A new test step takes both; a step that is slower by design gets a limit from
its own measured time by the same rule, written next to it.

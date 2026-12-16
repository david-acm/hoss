#!/usr/bin/env node
// Line coverage of Hoss.Ui's own scripts (src/Hoss.Ui/wwwroot/hoss-*.js) from V8 coverage files: the E2E shards'
// (tests/Hoss.E2eTests/JsCoverage.cs, HOSS_JS_COVERAGE) and Node's (NODE_V8_COVERAGE). Plain Node, no packages.
//
// Every input file is V8's precise block coverage, { result: [{ url, functions: [{ ranges: [{ startOffset, endOffset,
// count }] }] }] }. A script counts when its URL names one of our files: /_content/Hoss.Ui/hoss-x.js (the browser) or
// file://.../src/Hoss.Ui/wwwroot/hoss-x.js (Node). A line's count is the count of the innermost range around its first
// character; a line is measured when it holds code (not blank, a comment, or only closing brackets). Counts add up
// over every file, so a line is covered when any test, page or shard ran it. Every hoss-*.js is listed, measured or
// not, so a script no test loads shows as 0%.
//
// Usage: node tests/scripts/js-coverage.mjs [--root <repo>] <out-dir> <coverage-dir>...   (--root: default this repo)
// Writes <out-dir>/js.cobertura.xml (Cobertura, sources = the repo root, for diff-cover) and <out-dir>/js-summary.md
// (line coverage per file). Exits 1 when the inputs hold no coverage of our scripts at all (nothing was measured).
// Tested by tests/scripts/js-coverage.test.mjs (node --test).
import { existsSync, mkdirSync, readdirSync, readFileSync, statSync, writeFileSync } from "node:fs";
import { basename, dirname, join, relative, resolve } from "node:path";
import { fileURLToPath } from "node:url";

export const repoRoot = resolve(dirname(fileURLToPath(import.meta.url)), "../..");
export const scriptsDir = "src/Hoss.Ui/wwwroot";
const ours = /^hoss-[\w-]+\.js$/;

/** The repo-relative path of one of our scripts named by a coverage URL, or null. */
export function ourFile(url, root = repoRoot) {
  let path;
  try {
    path = url.startsWith("file:") ? fileURLToPath(url) : new URL(url).pathname;
  } catch {
    return null;
  }
  const name = basename(decodeURIComponent(path));
  if (!ours.test(name)) return null;
  if (url.startsWith("file:") && resolve(path) !== resolve(root, scriptsDir, name)) return null;
  if (!url.startsWith("file:") && !path.endsWith(`/_content/Hoss.Ui/${name}`)) return null;
  return existsSync(join(root, scriptsDir, name)) ? `${scriptsDir}/${name}` : null;
}

/** The lines of a source that hold code: 1-based line number -> offset of its first character. */
export function codeLines(source) {
  const lines = new Map();
  let offset = 0;
  let inComment = false;
  source.split("\n").forEach((text, index) => {
    const start = offset;
    offset += text.length + 1;
    let rest = text.trim();
    if (inComment) {
      const end = rest.indexOf("*/");
      if (end < 0) return;
      inComment = false;
      rest = rest.slice(end + 2).trim();
    }
    while (rest.startsWith("/*")) {
      const end = rest.indexOf("*/", 2);
      if (end < 0) { inComment = true; return; }
      rest = rest.slice(end + 2).trim();
    }
    if (rest === "" || rest.startsWith("//") || /^[}\])\s;,]+$/.test(rest)) return;
    lines.set(index + 1, start + text.length - text.trimStart().length);
  });
  return lines;
}

/** Line number -> count for one script's V8 functions; null when the ranges do not fit the source (another version). */
export function lineCounts(source, functions) {
  const ranges = functions.flatMap((f) => f.ranges);
  if (ranges.some((r) => r.endOffset > source.length + 1)) return null;
  const counts = new Map();
  for (const [line, at] of codeLines(source)) {
    let best = null;
    for (const r of ranges) {
      if (r.startOffset <= at && at < r.endOffset && (!best || r.endOffset - r.startOffset < best.endOffset - best.startOffset))
        best = r;
    }
    counts.set(line, best ? best.count : 0);
  }
  return counts;
}

function* coverageFiles(dir) {
  if (!existsSync(dir)) return;
  for (const name of readdirSync(dir)) {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) yield* coverageFiles(path);
    else if (name.endsWith(".json")) yield path;
  }
}

/** Merged line counts of our scripts over every V8 coverage file under the given folders. */
export function merge(dirs, root = repoRoot) {
  const files = new Map();   // repo path -> Map(line -> hits)
  const warnings = [];
  let measured = 0;
  const sources = new Map();
  for (const name of readdirSync(join(root, scriptsDir)).filter((n) => ours.test(n)).sort()) {
    const path = `${scriptsDir}/${name}`;
    sources.set(path, readFileSync(join(root, path), "utf8"));
    files.set(path, new Map([...codeLines(sources.get(path)).keys()].map((line) => [line, 0])));
  }
  for (const dir of dirs) {
    for (const file of coverageFiles(dir)) {
      let data;
      try {
        data = JSON.parse(readFileSync(file, "utf8"));
      } catch {
        warnings.push(`${file}: not JSON, skipped`);
        continue;
      }
      for (const script of data.result ?? []) {
        const path = ourFile(script.url ?? "", root);
        if (!path) continue;
        const counts = lineCounts(sources.get(path), script.functions ?? []);
        if (!counts) {
          warnings.push(`${file}: ${path}'s ranges do not fit the file on disk (another version), skipped`);
          continue;
        }
        measured++;
        const hits = files.get(path);
        for (const [line, count] of counts) hits.set(line, hits.get(line) + count);
      }
    }
  }
  return { files, measured, warnings };
}

const pct = (covered, total) => (total ? (100 * covered) / total : 100);
const rate = (covered, total) => (total ? covered / total : 1).toFixed(4);

export function cobertura(files, root = repoRoot) {
  let valid = 0, covered = 0;
  const classes = [];
  for (const [path, hits] of files) {
    const lines = [...hits].sort((a, b) => a[0] - b[0]);
    const done = lines.filter(([, n]) => n > 0).length;
    valid += lines.length;
    covered += done;
    classes.push(`<class name="${basename(path)}" filename="${path}" line-rate="${rate(done, lines.length)}" branch-rate="0" complexity="0"><methods/><lines>` +
      lines.map(([line, n]) => `<line number="${line}" hits="${n}"/>`).join("") + "</lines></class>");
  }
  return `<?xml version="1.0" encoding="utf-8"?>\n<coverage line-rate="${rate(covered, valid)}" branch-rate="0" ` +
    `lines-covered="${covered}" lines-valid="${valid}" branches-covered="0" branches-valid="0" complexity="0" version="1.9" timestamp="0">` +
    `<sources><source>${root}/</source></sources><packages><package name="Hoss.Ui.wwwroot" line-rate="${rate(covered, valid)}" ` +
    `branch-rate="0" complexity="0"><classes>${classes.join("")}</classes></package></packages></coverage>\n`;
}

export function summary(files, measured) {
  const rows = ["| Script | Lines | Covered | Line coverage |", "|---|---:|---:|---:|"];
  let valid = 0, covered = 0;
  for (const [path, hits] of files) {
    const total = hits.size, done = [...hits.values()].filter((n) => n > 0).length;
    valid += total;
    covered += done;
    rows.push(`| ${basename(path)} | ${total} | ${done} | ${pct(done, total).toFixed(1)}% |`);
  }
  rows.push(`| **All** | **${valid}** | **${covered}** | **${pct(covered, valid).toFixed(1)}%** |`);
  return `### JS coverage by script (${measured} measured load(s), merged)\n\n${rows.join("\n")}\n`;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const args = process.argv.slice(2);
  const root = args[0] === "--root" ? resolve(args.splice(0, 2)[1]) : repoRoot;
  const [out, ...dirs] = args;
  if (!out || dirs.length === 0) {
    console.error("usage: node tests/scripts/js-coverage.mjs <out-dir> <coverage-dir>...");
    process.exit(2);
  }
  const { files, measured, warnings } = merge(dirs.map((d) => resolve(d)), root);
  warnings.forEach((w) => console.error(`js-coverage: ${w}`));
  mkdirSync(out, { recursive: true });
  writeFileSync(join(out, "js.cobertura.xml"), cobertura(files, root));
  const text = summary(files, measured);
  writeFileSync(join(out, "js-summary.md"), text);
  console.log(text);
  if (measured === 0) {
    console.error(`js-coverage: no coverage of ${scriptsDir}/hoss-*.js under ${dirs.map((d) => relative(process.cwd(), d) || ".").join(", ")}`);
    process.exit(1);
  }
}

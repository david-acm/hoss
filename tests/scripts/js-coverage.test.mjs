// Tests for tests/scripts/js-coverage.mjs (V8 coverage of Hoss.Ui's scripts -> Cobertura + a summary), on a made-up
// repo in a temp folder. Plain Node: node --test tests/scripts/js-coverage.test.mjs
import { test } from "node:test";
import assert from "node:assert/strict";
import { execFileSync, spawnSync } from "node:child_process";
import { mkdirSync, mkdtempSync, readFileSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { pathToFileURL, fileURLToPath } from "node:url";
import { codeLines, lineCounts, merge, ourFile, cobertura, summary } from "./js-coverage.mjs";

const script = fileURLToPath(new URL("./js-coverage.mjs", import.meta.url));

// A file of five lines: code, a comment, code inside a function that never ran, a closing brace, code.
const SOURCE = "let a = 1;\n// a note\nfunction f() {\n  return 2;\n}\nf;\n";
const at = (text) => SOURCE.indexOf(text);
const RAN = [
  { functionName: "", ranges: [{ startOffset: 0, endOffset: SOURCE.length, count: 1 }] },
  { functionName: "f", ranges: [{ startOffset: at("function"), endOffset: at("}") + 1, count: 0 }] },
];

function repo() {
  const root = mkdtempSync(join(tmpdir(), "js-coverage-"));
  mkdirSync(join(root, "src/Hoss.Ui/wwwroot"), { recursive: true });
  writeFileSync(join(root, "src/Hoss.Ui/wwwroot/hoss-one.js"), SOURCE);
  writeFileSync(join(root, "src/Hoss.Ui/wwwroot/hoss-two.js"), "let b = 2;\n");
  writeFileSync(join(root, "src/Hoss.Ui/wwwroot/other.js"), "let c = 3;\n");
  return root;
}

function dump(root, name, result) {
  const dir = join(root, "cov");
  mkdirSync(dir, { recursive: true });
  writeFileSync(join(dir, name), JSON.stringify({ result }));
  return dir;
}

test("measures code lines only: not blank lines, comments or a lone closing bracket", () => {
  assert.deepEqual([...codeLines("a;\n\n// x\n/* y\n z */\n  b;\n});\n/** c */ d;\n").keys()], [1, 6, 8]);
});

test("counts a line by the innermost range around its first character", () => {
  const counts = lineCounts(SOURCE, RAN);
  assert.deepEqual(Object.fromEntries(counts), { 1: 1, 3: 0, 4: 0, 6: 1 });
});

test("refuses ranges that run past the file on disk (another version of it)", () => {
  assert.equal(lineCounts("a;\n", RAN), null);
});

test("knows our scripts by the browser's and Node's URLs, and nothing else", () => {
  const root = repo();
  assert.equal(ourFile("http://127.0.0.1:5000/_content/Hoss.Ui/hoss-one.js?v=3", root), "src/Hoss.Ui/wwwroot/hoss-one.js");
  assert.equal(ourFile(pathToFileURL(join(root, "src/Hoss.Ui/wwwroot/hoss-one.js")).href, root), "src/Hoss.Ui/wwwroot/hoss-one.js");
  assert.equal(ourFile("http://127.0.0.1:5000/_content/Hoss.Ui/other.js", root), null);
  assert.equal(ourFile("http://127.0.0.1:5000/_content/MudBlazor/hoss-one.js", root), null);
  assert.equal(ourFile(pathToFileURL(join(root, "tests/hoss-one.js")).href, root), null);
  assert.equal(ourFile("http://127.0.0.1:5000/_content/Hoss.Ui/hoss-gone.js", root), null);
});

test("merges pages and shards: a line counts as covered when any of them ran it", () => {
  const root = repo();
  const url = "http://localhost/_content/Hoss.Ui/hoss-one.js";
  const ranF = [RAN[0], { functionName: "f", ranges: [{ ...RAN[1].ranges[0], count: 1 }] }];
  dump(root, "a.json", [{ url, functions: RAN }]);
  const dir = dump(root, "b.json", [{ url, functions: ranF }, { url: "http://localhost/_framework/blazor.web.js", functions: [] }]);
  const { files, measured } = merge([dir], root);
  assert.equal(measured, 2);
  assert.deepEqual(Object.fromEntries(files.get("src/Hoss.Ui/wwwroot/hoss-one.js")), { 1: 2, 3: 1, 4: 1, 6: 2 });
});

test("lists every script, a script no test loaded at 0%", () => {
  const root = repo();
  const dir = dump(root, "a.json", [{ url: "http://localhost/_content/Hoss.Ui/hoss-one.js", functions: RAN }]);
  const { files, measured } = merge([dir], root);
  assert.deepEqual([...files.keys()], ["src/Hoss.Ui/wwwroot/hoss-one.js", "src/Hoss.Ui/wwwroot/hoss-two.js"]);
  assert.match(summary(files, measured), /\| hoss-one\.js \| 4 \| 2 \| 50\.0% \|/);
  assert.match(summary(files, measured), /\| hoss-two\.js \| 1 \| 0 \| 0\.0% \|/);
  assert.match(summary(files, measured), /\| \*\*All\*\* \| \*\*5\*\* \| \*\*2\*\* \| \*\*40\.0%\*\* \|/);
});

test("writes Cobertura that names each script from the repo root", () => {
  const root = repo();
  const dir = dump(root, "a.json", [{ url: "http://localhost/_content/Hoss.Ui/hoss-one.js", functions: RAN }]);
  const xml = cobertura(merge([dir], root).files, root);
  assert.match(xml, new RegExp(`<source>${root}/</source>`));
  assert.match(xml, /<class name="hoss-one\.js" filename="src\/Hoss\.Ui\/wwwroot\/hoss-one\.js" line-rate="0\.5000"/);
  assert.match(xml, /<line number="3" hits="0"\/>/);
});

test("the command writes the report and the summary", () => {
  const root = repo();
  const dir = dump(root, "a.json", [{ url: "http://localhost/_content/Hoss.Ui/hoss-one.js", functions: RAN }]);
  const out = join(root, "out");
  const printed = execFileSync(process.execPath, [script, "--root", root, out, dir], { encoding: "utf8" });
  assert.match(printed, /JS coverage by script \(1 measured load\(s\), merged\)/);
  assert.match(readFileSync(join(out, "js.cobertura.xml"), "utf8"), /hoss-one\.js/);
  assert.match(readFileSync(join(out, "js-summary.md"), "utf8"), /hoss-two\.js/);
});

test("the command fails when nothing of ours was measured", () => {
  const root = repo();
  const dir = dump(root, "a.json", [{ url: "http://localhost/_framework/blazor.web.js", functions: [] }]);
  const run = spawnSync(process.execPath, [script, "--root", root, join(root, "out"), dir], { encoding: "utf8" });
  assert.equal(run.status, 1);
  assert.match(run.stderr, /no coverage of src\/Hoss\.Ui\/wwwroot\/hoss-\*\.js/);
});

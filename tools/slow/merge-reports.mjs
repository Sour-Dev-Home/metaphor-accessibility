// Merges the JSON reports of the sharded Stryker run (#1475) into one report, a per-file Markdown table and the score.
//   node tools/slow/merge-reports.mjs <output folder> <mutation-report.json>...
// Each shard mutates different files, so merging is the union of their `files`; a file in two shards is an error.
// The score is Stryker's: (Killed + Timeout) / (Killed + Timeout + Survived + NoCoverage), in percent; CompileError,
// Ignored and RuntimeError mutants don't count. On the 2026-12-04 baseline (5726 + 43 detected, 1326 survived,
// 706 without coverage) that is 73.95. Prints "The final mutation score is NN.NN %", the line Stryker prints.
import { mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";

const [out, ...inputs] = process.argv.slice(2);
if (!out || inputs.length === 0) {
  console.error("usage: node merge-reports.mjs <output folder> <mutation-report.json>...");
  process.exit(2);
}

const merged = { files: {} };
for (const input of inputs) {
  const report = JSON.parse(readFileSync(input, "utf8"));
  // The baseline an incremental run reads needs the tests too (testFiles, which mutants' coveredBy/killedBy ids name).
  for (const key of ["schemaVersion", "thresholds", "projectRoot", "framework", "system"]) merged[key] ??= report[key];
  if (report.testFiles) merged.testFiles = { ...merged.testFiles, ...report.testFiles };
  for (const [file, data] of Object.entries(report.files)) {
    if (file in merged.files) {
      console.error(`${file} is in two shards' reports (${input}); the shards overlap`);
      process.exit(1);
    }
    merged.files[file] = data;
  }
}

const detected = new Set(["Killed", "Timeout"]);
const undetected = new Set(["Survived", "NoCoverage"]);
const tally = (mutants) => {
  const t = { detected: 0, undetected: 0 };
  for (const m of mutants) {
    if (detected.has(m.status)) t.detected++;
    else if (undetected.has(m.status)) t.undetected++;
  }
  return t;
};
const percent = (t) => (t.detected + t.undetected === 0 ? null : (100 * t.detected) / (t.detected + t.undetected));
const slashes = (path) => path.replaceAll("\\", "/");
const root = merged.projectRoot ? slashes(merged.projectRoot).replace(/\/$/, "") + "/" : "";
const relative = (file) => (root && slashes(file).startsWith(root) ? slashes(file).slice(root.length) : slashes(file));

const rows = Object.entries(merged.files)
  .map(([file, { mutants }]) => ({ file: relative(file), ...tally(mutants) }))
  .sort((a, b) => a.file.localeCompare(b.file));
const total = rows.reduce((s, r) => ({ detected: s.detected + r.detected, undetected: s.undetected + r.undetected }),
  { detected: 0, undetected: 0 });
const show = (t) => (percent(t) === null ? "n/a" : percent(t).toFixed(2) + "%");

mkdirSync(out, { recursive: true });
writeFileSync(join(out, "mutation-report.json"), JSON.stringify(merged));
writeFileSync(join(out, "mutation-report.md"), [
  "## Mutation score by file (merged from the shards)\n",
  "| File | Score | Killed or timed out | Survived or uncovered |\n|---|---|---|---|",
  ...rows.map((r) => `| ${r.file} | ${show(r)} | ${r.detected} | ${r.undetected} |`),
  `| All files | ${show(total)} | ${total.detected} | ${total.undetected} |`,
  "",
].join("\n"));
if (percent(total) === null) {
  console.error("the merged report has no mutant to score");
  process.exit(1);
}
console.log(`The final mutation score is ${percent(total).toFixed(2)} %`);

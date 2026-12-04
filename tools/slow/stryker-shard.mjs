// Prints the source files one shard of the sharded Stryker run mutates (#1475), one path per line, relative to the
// project folder, for Stryker's --mutate option (docs/raw-sources/stryker-net-mutate-concurrency-2026-12-04.md).
//   node tools/slow/stryker-shard.mjs <project folder> <shard 1..N> <N>
// Files are dealt largest first (by line count, a stand-in for mutant count) to the shard with the fewest lines so far,
// so every shard gets about the same work and the shards together cover each file exactly once.
import { readdirSync, readFileSync } from "node:fs";
import { join, relative } from "node:path";

const [dir, shardArg, countArg] = process.argv.slice(2);
const shard = Number(shardArg);
const count = Number(countArg);
if (!dir || !Number.isInteger(shard) || !Number.isInteger(count) || count < 1 || shard < 1 || shard > count) {
  console.error("usage: node stryker-shard.mjs <project folder> <shard 1..N> <N>");
  process.exit(2);
}

const files = [];
const walk = (folder) => {
  for (const entry of readdirSync(folder, { withFileTypes: true })) {
    if (entry.isDirectory()) {
      if (entry.name !== "bin" && entry.name !== "obj") walk(join(folder, entry.name));
    } else if (entry.name.endsWith(".cs")) {
      const path = join(folder, entry.name);
      files.push({ path: relative(dir, path).replaceAll("\\", "/"), lines: readFileSync(path, "utf8").split("\n").length });
    }
  }
};
walk(dir);

files.sort((a, b) => b.lines - a.lines || a.path.localeCompare(b.path));
const load = new Array(count).fill(0);
const mine = [];
for (const file of files) {
  const target = load.indexOf(Math.min(...load));
  load[target] += file.lines;
  if (target === shard - 1) mine.push(file.path);
}
if (mine.length === 0) {
  console.error(`shard ${shard} of ${count} has no files (${files.length} in ${dir})`);
  process.exit(1);
}
console.log(mine.sort().join("\n"));

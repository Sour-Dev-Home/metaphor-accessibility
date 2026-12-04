// Prints the source files one shard of the sharded Stryker run mutates (#1475), one path per line, relative to the
// project folder, for Stryker's --mutate option (docs/raw-sources/stryker-net-mutate-concurrency-2026-12-04.md).
//   node tools/slow/stryker-shard.mjs <project folder> <shard 1..N> <N> [<base config> <output config>]
// With the two config paths it writes the base Stryker config plus this shard's "mutate" list instead of printing.
// Files are dealt largest first (by line count, a stand-in for mutant count) to the shard with the fewest lines so far,
// so every shard gets about the same work and the shards together cover each file exactly once.
import { readdirSync, readFileSync, writeFileSync } from "node:fs";
import { join, relative } from "node:path";

const [dir, shardArg, countArg, baseConfig, outConfig] = process.argv.slice(2);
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
mine.sort();
if (baseConfig && outConfig) {
  // Stryker 4.16's --mutate takes one value per flag (a repeated flag fails: "Unrecognized command or argument"),
  // so the list goes in a config file: the base config (the test filter, the reporters) plus "mutate".
  const config = JSON.parse(readFileSync(baseConfig, "utf8"));
  config["stryker-config"].mutate = mine;
  writeFileSync(outConfig, JSON.stringify(config, null, 2));
} else {
  console.log(mine.join("\n"));
}

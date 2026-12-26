import assert from "node:assert/strict";
import test from "node:test";

import { changedVersions, isShipped, manifestForUsers, nugetVersions, runtimePackages } from "../scripts/release-needed.mjs";

const SHIPPED = ["src/**", "esbuild.js", "!**/*.md"];

test("only files in the list are shipped, and an exclusion wins", () => {
  assert.equal(isShipped("src/App/deep/file.ts", SHIPPED), true);
  assert.equal(isShipped("src/App/README.md", SHIPPED), false);
  assert.equal(isShipped("README.md", SHIPPED), false);
  assert.equal(isShipped(".github/workflows/ci.yml", SHIPPED), false);
  assert.equal(isShipped("tools/esbuild.js", SHIPPED), false);
});

test("scripts and development packages do not change the manifest for users", () => {
  const before = { name: "a", version: "1", scripts: { test: "x" }, devDependencies: { esbuild: "1" } };
  const after = { name: "a", version: "2", scripts: {}, devDependencies: { esbuild: "2" } };
  assert.equal(manifestForUsers(JSON.stringify(before)), manifestForUsers(JSON.stringify(after)));
  assert.notEqual(manifestForUsers(JSON.stringify(before)), manifestForUsers(JSON.stringify({ ...before, engines: { vscode: "2" } })));
});

test("only npm packages that are part of the bundle count", () => {
  const lock = (lit, esbuild) =>
    JSON.stringify({ packages: { "": { version: "9" }, "node_modules/lit": { version: lit }, "node_modules/esbuild": { version: esbuild, dev: true } } });
  const compare = (before, after) => changedVersions(runtimePackages(before), runtimePackages(after));
  assert.deepEqual(compare(lock("1", "1"), lock("1", "2")), []);
  assert.deepEqual(compare(lock("1", "1"), lock("2", "1")), ["node_modules/lit: 1 -> 2"]);
});

test("only NuGet packages of the product count", () => {
  const props = (product, tests) => `<PackageVersion Include="Product" Version="${product}" />\n<PackageVersion Include="Moq" Version="${tests}" />`;
  const compare = (before, after) => changedVersions(...[before, after].map((text) => nugetVersions(text, new Set(["Product"]))));
  assert.deepEqual(compare(props("1", "1"), props("1", "2")), []);
  assert.deepEqual(compare(props("1", "1"), props("2", "1")), ["Product: 1 -> 2"]);
});

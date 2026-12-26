#!/usr/bin/env node
// Single source of truth for "is this change green?".
// Used by the PDCA check step, the commit gate hook and CI.
// Cross-platform (Windows, macOS, Linux): only needs Node, the .NET SDK and git.
//
// Usage: node scripts/check.mjs [--skip-web] [--skip-dotnet]
import { spawnSync } from 'node:child_process'
import { existsSync, mkdirSync, writeFileSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'
import { workingTree } from './fingerprint.mjs'

const root = join(dirname(fileURLToPath(import.meta.url)), '..')
const web = join(root, 'web')
const args = new Set(process.argv.slice(2))
const env = { ...process.env, DOTNET_CLI_TELEMETRY_OPTOUT: '1', DOTNET_NOLOGO: '1' }

function run(label, cmd, cmdArgs, cwd) {
  console.log(`\n==> ${label}`)
  const result = spawnSync(cmd, cmdArgs, { cwd, env, stdio: 'inherit', shell: process.platform === 'win32' })
  if (result.status !== 0) {
    console.error(`\nCHECK FAILED at step: ${label}`)
    process.exit(result.status ?? 1)
  }
}

run('scripts: test', 'node', ['--test', 'scripts/commit-gate.test.mjs'], root)

if (!args.has('--skip-dotnet')) {
  run('dotnet build', 'dotnet', ['build', 'Cmdb.slnx', '-c', 'Release', '--nologo'], root)
  run('dotnet test', 'dotnet', ['test', 'Cmdb.slnx', '-c', 'Release', '--no-build', '--nologo'], root)
}

if (!args.has('--skip-web')) {
  if (!existsSync(join(web, 'node_modules'))) run('web: npm ci', 'npm', ['ci'], web)
  run('web: lint', 'npm', ['run', 'lint'], web)
  run('web: test', 'npm', ['test'], web)
  run('web: build', 'npm', ['run', 'build'], web)
}

// Record which working-tree state passed, so the commit gate can tell whether
// anything has changed since the last green run. Partial runs don't count.
if (args.size === 0) {
  const stateDir = join(root, '.pdca')
  mkdirSync(stateDir, { recursive: true })
  writeFileSync(
    join(stateDir, 'last-green.json'),
    JSON.stringify({ tree: workingTree(root), at: new Date().toISOString() }, null, 2) + '\n',
  )
}

console.log('\nALL CHECKS PASSED')

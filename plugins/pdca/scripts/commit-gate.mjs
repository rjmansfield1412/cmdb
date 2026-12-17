#!/usr/bin/env node
// PreToolUse hook: refuse `git commit` unless the current working tree is the
// exact state that last passed `node scripts/check.mjs`. This makes "Check"
// a hard gate rather than a suggestion. Exit code 2 blocks the tool call and
// shows stderr to Claude.
import { existsSync, readFileSync } from 'node:fs'
import { join } from 'node:path'
import { pathToFileURL } from 'node:url'

const input = JSON.parse(readFileSync(0, 'utf8') || '{}')
const command = input?.tool_input?.command ?? ''

if (!/\bgit\b[^\n;&|]*\bcommit\b/.test(command) || /--allow-empty\b/.test(command)) process.exit(0)

const root = process.env.CLAUDE_PROJECT_DIR || input.cwd || process.cwd()
const fingerprintModule = join(root, 'scripts', 'fingerprint.mjs')
if (!existsSync(fingerprintModule)) process.exit(0) // not a PDCA-enabled repo

const { fingerprint } = await import(pathToFileURL(fingerprintModule).href)
const statePath = join(root, '.pdca', 'last-green.json')
const last = existsSync(statePath) ? JSON.parse(readFileSync(statePath, 'utf8')) : null

let current
try {
  current = fingerprint(root)
} catch {
  process.exit(0) // e.g. no commits yet; let git report its own errors
}

if (last?.fingerprint === current) process.exit(0)

console.error(
  [
    'PDCA commit gate: these changes have not passed the Check step.',
    last ? `The last green run (${last.at}) was for a different working tree.` : 'No green run is recorded.',
    'Run `node scripts/check.mjs` (or /pdca:check), fix any failures, then commit.',
  ].join('\n'),
)
process.exit(2)

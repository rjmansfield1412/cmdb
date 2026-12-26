#!/usr/bin/env node
// Run by .githooks/pre-commit for commits by Claude. Refuses one unless what it records is exactly what last passed
// `node scripts/check.mjs`. This makes "Check" a hard gate rather than a suggestion. A git hook rather than a
// Claude Code one, because project threads don't run a repository's Claude Code hooks.
import { existsSync, readFileSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'
import { committedTree, stagedTree } from './fingerprint.mjs'

const root = join(dirname(fileURLToPath(import.meta.url)), '..')
const staged = stagedTree(root)
if (staged === committedTree(root)) process.exit(0) // only PDCA notes, or only the message

const statePath = join(root, '.pdca', 'last-green.json')
const last = existsSync(statePath) ? JSON.parse(readFileSync(statePath, 'utf8')) : null
if (last?.tree === staged) process.exit(0)

console.error(
  [
    'PDCA commit gate: what you are committing has not passed the Check step.',
    last ? `The last green run (${last.at}) was for different files. Is everything staged?` : 'No green run is recorded.',
    'Run `node scripts/check.mjs` (or /pdca-check), fix any failures, stage every file, then commit.',
  ].join('\n'),
)
process.exit(1)

import assert from 'node:assert/strict'
import { spawnSync } from 'node:child_process'
import { cpSync, mkdirSync, mkdtempSync, rmSync, utimesSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { dirname, join } from 'node:path'
import { afterEach, beforeEach, test } from 'node:test'
import { fileURLToPath } from 'node:url'
import { workingTree } from './fingerprint.mjs'

const repository = join(dirname(fileURLToPath(import.meta.url)), '..')
// Without the variables git sets for its hooks, so these tests never touch the real repository.
const cleanEnv = Object.fromEntries(Object.entries(process.env).filter(([key]) => !key.startsWith('GIT_') && key !== 'CLAUDECODE'))
let root

const git = (args, env = { CLAUDECODE: '1' }) => spawnSync('git', args, { cwd: root, env: { ...cleanEnv, ...env }, encoding: 'utf8' })
const write = (path, text) => {
  mkdirSync(dirname(join(root, path)), { recursive: true })
  writeFileSync(join(root, path), text)
}
/** Records the files as they are now as green, as check.mjs does. */
const passCheck = () => write('.pdca/last-green.json', JSON.stringify({ tree: workingTree(root), at: 'now' }))
const commits = () => Number(git(['rev-list', '--count', 'HEAD']).stdout)
const assertCommitted = (result) => assert.equal(result.status, 0, result.stderr)
const assertRefused = (result) => {
  assert.notEqual(result.status, 0)
  assert.match(result.stderr, /PDCA commit gate/)
  assert.equal(commits(), 1)
}

beforeEach(() => {
  root = mkdtempSync(join(tmpdir(), 'cmdb-gate-'))
  for (const path of ['.githooks', 'scripts/commit-gate.mjs', 'scripts/fingerprint.mjs']) cpSync(join(repository, path), join(root, path), { recursive: true })
  write('.gitignore', '.pdca/\n')
  write('code.txt', 'one')
  git(['init', '-q'])
  git(['config', 'user.name', 'Test'])
  git(['config', 'user.email', 'test@example.com'])
  git(['config', 'commit.gpgsign', 'false'])
  git(['add', '-A'])
  assertCommitted(git(['commit', '-qm', 'first']))
  git(['config', 'core.hooksPath', '.githooks'])
})
afterEach(() => rmSync(root, { recursive: true, force: true }))

test('refuses a change that was never checked', () => {
  write('code.txt', 'two')
  assertRefused(git(['commit', '-qam', 'x']))
})

test('allows exactly what passed, including new and deleted files', () => {
  write('new.txt', 'new')
  rmSync(join(root, 'code.txt'))
  passCheck()
  git(['add', '-A'])
  assertCommitted(git(['commit', '-qm', 'x']))
})

test('allows commit -a when it takes in everything that passed', () => {
  write('code.txt', 'two')
  passCheck()
  assertCommitted(git(['commit', '-qam', 'x']))
})

test('refuses a change made after the check', () => {
  write('code.txt', 'two')
  passCheck()
  write('code.txt', 'three')
  assertRefused(git(['commit', '-qam', 'x']))
})

test('refuses a commit that leaves out a new file that was checked', () => {
  write('code.txt', 'two')
  write('new.txt', 'needed by code.txt')
  passCheck()
  assertRefused(git(['commit', '-qam', 'x']))
})

test('allows PDCA notes on their own, and next to a checked change', () => {
  write('docs/pdca/001/plan.md', 'plan')
  git(['add', '-A'])
  assertCommitted(git(['commit', '-qm', 'plan']))
  write('code.txt', 'two')
  passCheck()
  write('docs/pdca/001/review.md', 'review')
  git(['add', '-A'])
  assertCommitted(git(['commit', '-qm', 'change']))
})

test('allows a note that was edited again after staging', () => {
  write('docs/pdca/001/plan.md', 'plan')
  git(['add', '-A'])
  write('docs/pdca/001/plan.md', 'plan, edited')
  assertCommitted(git(['commit', '-qm', 'plan']))
})

test('counts ignored files added on purpose and executable bits', () => {
  write('.pdca/kept.txt', 'kept')
  git(['add', '-f', '.pdca/kept.txt'])
  git(['config', 'core.fileMode', 'false'])
  git(['update-index', '--chmod=+x', 'code.txt'])
  passCheck()
  assertCommitted(git(['commit', '-qm', 'x']))
})

test('sees an edit that leaves the length and the file time the same', () => {
  const setText = (text) => {
    write('code.txt', text)
    utimesSync(join(root, 'code.txt'), 1_700_000_000, 1_700_000_000)
  }
  git(['config', 'core.trustctime', 'false'])
  setText('two')
  git(['add', '-A'])
  const staged = workingTree(root)
  setText('six')
  assert.notEqual(workingTree(root), staged)
})

test('leaves alone commits that people make themselves', () => {
  write('code.txt', 'two')
  assertCommitted(git(['commit', '-qam', 'x'], {}))
})

test('works from a folder inside the repository', () => {
  write('code.txt', 'two')
  const result = spawnSync('git', ['commit', '-qam', 'x'], { cwd: join(root, 'scripts'), env: { ...cleanEnv, CLAUDECODE: '1' }, encoding: 'utf8' })
  assertRefused(result)
})

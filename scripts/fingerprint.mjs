// Hash of the working tree's changes relative to HEAD, ignoring PDCA notes and
// build output, so "checked" state can be compared with "about to commit" state.
import { execFileSync } from 'node:child_process'
import { createHash } from 'node:crypto'
import { readFileSync } from 'node:fs'
import { join } from 'node:path'

const EXCLUDE = [':(exclude)docs/pdca', ':(exclude).pdca']
const EMPTY_TREE = '4b825dc642cb6eb9a060e54bf8d69288fbee4904'

function git(root, args) {
  return execFileSync('git', args, { cwd: root, encoding: 'buffer', maxBuffer: 256 * 1024 * 1024, stdio: ['ignore', 'pipe', 'ignore'] })
}

function head(root) {
  try {
    return git(root, ['rev-parse', '--verify', '--quiet', 'HEAD']).toString().trim()
  } catch {
    return EMPTY_TREE // repository has no commits yet
  }
}

export function fingerprint(root) {
  const hash = createHash('sha256')
  const base = head(root)
  hash.update(base)
  hash.update(git(root, ['diff', base, '--binary', '--', '.', ...EXCLUDE]))
  const untracked = git(root, ['ls-files', '--others', '--exclude-standard', '-z', '--', '.', ...EXCLUDE])
    .toString()
    .split('\0')
    .filter(Boolean)
    .sort()
  for (const file of untracked) {
    hash.update(file)
    hash.update(readFileSync(join(root, file)))
  }
  return hash.digest('hex')
}

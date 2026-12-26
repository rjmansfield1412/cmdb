// Names file states by git tree id, so "what passed the check" can be compared with "what is about to be committed".
// Staging a file or committing it does not change the id, only its content does. PDCA notes are left out,
// because they are written after the check.
import { execFileSync } from 'node:child_process'
import { copyFileSync, existsSync, mkdtempSync, rmSync, utimesSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join, resolve } from 'node:path'

const NOTES = 'docs/pdca'

function git(root, args, index) {
  const env = index ? { ...process.env, GIT_INDEX_FILE: index } : process.env
  return execFileSync('git', args, { cwd: root, env, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'] }).trim()
}

/** Fills a throwaway index with `fill`, so the real one is never touched, and returns the id of its tree without the notes. */
function treeOf(root, fill) {
  const dir = mkdtempSync(join(tmpdir(), 'cmdb-index-'))
  try {
    const index = join(dir, 'index')
    fill(index)
    git(root, ['rm', '-r', '-f', '-q', '--cached', '--ignore-unmatch', '--', NOTES], index)
    return git(root, ['write-tree'], index)
  } finally {
    rmSync(dir, { recursive: true, force: true })
  }
}

const hasCommits = (root) => {
  try {
    git(root, ['rev-parse', '--verify', '--quiet', 'HEAD'])
    return true
  } catch {
    return false
  }
}

/** The last commit. */
export const committedTree = (root) => treeOf(root, (index) => git(root, ['read-tree', hasCommits(root) ? 'HEAD' : '--empty'], index))

/** Copies the index git is using: the real one, or the one it names for its hooks, for example with `git commit -a`. */
function copyIndex(root, index) {
  const current = resolve(root, git(root, ['rev-parse', '--git-path', 'index']))
  if (!existsSync(current)) return git(root, ['read-tree', '--empty'], index)
  copyFileSync(current, index)
  // Git trusts file times older than the index. A very old index makes it compare contents instead.
  utimesSync(index, 1, 1)
}

/**
 * Everything in the working tree that git doesn't ignore, staged or not. Starts from the index, so ignored files that
 * were added on purpose and executable bits set with `git update-index` count too.
 */
export const workingTree = (root) =>
  treeOf(root, (index) => {
    copyIndex(root, index)
    git(root, ['add', '-A'], index)
  })

/** What `git commit` is about to record. */
export const stagedTree = (root) => treeOf(root, (index) => copyIndex(root, index))

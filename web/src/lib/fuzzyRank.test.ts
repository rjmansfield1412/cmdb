import { describe, expect, it } from 'vitest'
import { allowedEdits, editDistance, rankByName } from './fuzzyRank'

const names = (items: { name: string }[]) => items.map((i) => i.name)

describe('editDistance', () => {
  it('counts a swap of neighbouring letters as one edit', () => {
    expect(editDistance('redsi', 'redis')).toBe(1)
    expect(editDistance('nginx', 'nginx')).toBe(0)
    expect(editDistance('kafka', 'kafkaesque')).toBe(5)
  })
})

describe('allowedEdits', () => {
  it('allows more edits for longer words, like the search API', () => {
    expect([allowedEdits(3), allowedEdits(4), allowedEdits(7), allowedEdits(8)]).toEqual([0, 1, 1, 2])
  })
})

describe('rankByName', () => {
  const products = [{ name: 'Apache Kafka' }, { name: 'Redis' }, { name: 'Elasticsearch' }, { name: 'Kafka Connect' }, { name: 'RedisInsight' }]

  it('puts names that start with the text first, then names that contain it', () => {
    expect(names(rankByName(products, 'kafka', (p) => p.name))).toEqual(['Kafka Connect', 'Apache Kafka'])
  })

  it('ignores case', () => {
    expect(names(rankByName(products, 'REDIS', (p) => p.name))).toEqual(['Redis', 'RedisInsight'])
  })

  it('falls back to close spellings', () => {
    expect(names(rankByName(products, 'elastcsearch', (p) => p.name))).toEqual(['Elasticsearch'])
    expect(names(rankByName(products, 'redsi', (p) => p.name))).toEqual(['Redis', 'RedisInsight'])
  })

  it('treats a mistyped start of a word as close, for search as you type', () => {
    expect(names(rankByName(products, 'elastc', (p) => p.name))).toEqual(['Elasticsearch'])
    expect(names(rankByName(products, 'elastcs', (p) => p.name))).toEqual(['Elasticsearch'])
    expect(names(rankByName(products, 'kafak', (p) => p.name))).toEqual(['Apache Kafka', 'Kafka Connect'])
  })

  it('lists everything by name when nothing is typed', () => {
    expect(names(rankByName(products, ' ', (p) => p.name))).toEqual([
      'Apache Kafka',
      'Elasticsearch',
      'Kafka Connect',
      'Redis',
      'RedisInsight',
    ])
  })
})

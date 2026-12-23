const list = new Intl.ListFormat('en-GB', { type: 'conjunction' })

/** "A", "A and B" or "A, B and C". */
export const joinWords = (words: readonly string[]): string => list.format(words)

/** "1 virtual machine" or "3 virtual machines". */
export const counted = (count: number, noun: string): string => `${count} ${noun}${count === 1 ? '' : 's'}`

/** Trimmed text, or null when blank, the way the API takes optional text. */
export const orNull = (value: string): string | null => value.trim() || null

const collator = new Intl.Collator('en', { numeric: true, sensitivity: 'base' })

/** Compares two free-text versions so that numbers inside them sort as numbers ("7.2" before "7.10"). */
export const compareVersions = (a: string, b: string): number => collator.compare(a, b)

/** A sorted copy of the versions. */
export const sortVersions = (versions: readonly string[]): string[] => [...versions].sort(compareVersions)

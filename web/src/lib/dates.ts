const when = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' })

/** A point in time in the person's own time zone, such as "21 Dec 2026, 10:00". */
export const formatWhen = (iso: string): string => when.format(new Date(iso))

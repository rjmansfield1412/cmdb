/** What was typed in a search picker, and what was picked. Typing again clears the pick. */
export type Picked = { text: string; id?: string }

export const nothingPicked: Picked = { text: '' }

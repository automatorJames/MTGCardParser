/** The days of the week, of which there are eight. Notices, the paper and people all go by the same ones. */
export const WEEK = ['Monday', 'Tuesday', 'Also Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Nearly Sunday', 'Sunday'] as const
export const dayName = (day: number): string => WEEK[((day % WEEK.length) + WEEK.length) % WEEK.length]

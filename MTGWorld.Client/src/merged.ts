/** Several lists by name made into one. Two things of one name would each be taken for the other, and nobody would hear of it, so that is refused. */
export function merged<T>(what: string, ...lists: Record<string, T>[]): Record<string, T> {
  const all: Record<string, T> = {}
  for (const list of lists) for (const [name, x] of Object.entries(list)) {
    if (name in all) throw new Error(`There are two ${what} called ${name}.`)
    all[name] = x
  }
  return all
}

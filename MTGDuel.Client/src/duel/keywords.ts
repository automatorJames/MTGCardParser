// What a card shows of its keywords beside its printed text (kept free of imports, so `npm test` can load it).

/** The live keywords the printed text has no line for ("Flying", "Ward {2}", "Flying, vigilance" are lines of their own). */
export function gainedKeywords(keywords: string[] | undefined, oracleText: string | undefined, zone: string) {
  // Without printed text (a token, a card the catalog lacks) the text box lists the keywords already.
  if (!keywords?.length || oracleText == null || zone !== 'Battlefield') return []
  const lines = oracleText.toLowerCase().split('\n').map((l) => l.replace(/\(.*?\)/g, '').trim())
  const printed = (k: string) => {
    const kw = k.toLowerCase()
    return lines.some((l) => l.startsWith(kw) || l.split(/[,;]/).some((part) => part.trim().startsWith(kw)))
  }
  return keywords.filter((k) => !printed(k))
}

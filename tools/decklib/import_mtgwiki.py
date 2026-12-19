"""Imports the decklists on mtg.wiki (the Magic: The Gathering Wiki) into the deck library, under the source "mtgwiki".

Usage: python -I tools/decklib/import_mtgwiki.py

The wiki writes a deck as a <d title="..."> block of "N Card name" lines under type headings, with "Sideboard" heading
the sideboard. Its pages with one are found through the wiki's search (insource), read as raw wikitext, one request a
second, cached. Tournament pages (championships, Pro Tours, Grand Prix, nationals, invitationals) are what the wiki has
that no other source does: the 1990s and early 2000s events. A page about a product's decks makes them precons; anything
else (archetype and format articles) is tagged community.
"""
import collections
import hashlib
import html
import json
import os
import re
import sys
import urllib.parse

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import Fetcher, Pool, build, colors_of, describe, save, slug  # noqa: E402

API = "https://mtg.wiki/api.php"
PAGE = "https://mtg.wiki/page/"
TOURNAMENT = re.compile(r"championship|pro tour|grand prix|nationals|national championship|invitational|masters|world cup|regional|"
                        r"open|players tour|mythic championship|arena championship|qualifier|eternal weekend|magicfest|series", re.I)
PRECON = re.compile(r"commander|theme deck|intro pack|starter|precon|planeswalker deck|duel deck|event deck|challenger|welcome deck|"
                    r"game night|brawl deck|clash pack|guild kit|jumpstart|deck builder", re.I)
HEADINGS = re.compile(r"^(creatures?|instants?|sorcer(y|ies)|artifacts?|enchantments?|lands?|planeswalkers?|battles?|spells?|other|"
                      r"commanders?|companion|tribal|kindred|maindeck|main deck|deck)\b.*$", re.I)


def pages(fetch):
    titles, offset = [], 0
    while offset is not None:
        q = urllib.parse.urlencode({"action": "query", "list": "search", "srsearch": 'insource:"<d title"', "srlimit": 50,
                                    "sroffset": offset, "format": "json", "srwhat": "text"})
        data = json.loads(fetch.get(f"{API}?{q}"))
        titles += [x["title"] for x in data["query"]["search"]]
        offset = data.get("continue", {}).get("sroffset")
    return titles


def clean(name):
    name = re.sub(r"\[\[(?:[^|\]]*\|)?([^\]]*)\]\]", r"\1", name)
    name = re.sub(r"\{\{[^}]*\}\}|<[^>]*>|''+", "", name)
    name = re.sub(r"\s*[\(\[].*$", "", name)  # "(foil)", "[sic]"
    return html.unescape(name).strip(" *·-")


def decks_in(text):
    # (A title is one line: some pages leave its closing quote out.)
    for m in re.finditer(r'<d\s+title\s*=\s*"([^"\n>]*)"?[^>\n]*>(.*?)</d>', text, re.S | re.I):
        title, body = m.group(1), m.group(2)
        main, side, part = [], [], "main"
        for line in body.splitlines():
            line = line.strip()
            if not line:
                continue
            if re.match(r"^side\s*board", line, re.I):
                part = "side"
                continue
            entry = re.match(r"^(\d+)\s*x?\s+(.+)$", line)
            if entry:
                (main if part == "main" else side).append({"name": clean(entry.group(2)), "count": int(entry.group(1))})
            elif not HEADINGS.match(line):
                pass
        yield clean(title), main, side


GENERIC = re.compile(r"^(the\s+)?((first|second|third|fourth|fifth|sixth|final|top\s*\d+|winning|finalist|winner|champion|"
                     r"semi-?finalist|quarter-?finalist|runner-up|duplicate|booster|draft|sealed|constructed|limited|standard|extended|"
                     r"block|team|rochester|auction|type\s*[12i]+|classic|vintage|legacy|modern|deck|decklist|list|\d+(st|nd|rd|th)?)\b[\s,.:-]*)*$", re.I)


def unnamed(title, people):
    """A deck title without a player's name it starts with ("Sam Black Red Goblins" on a page linking [[Sam Black]])."""
    for person in people:
        if title.startswith(person + " ") and len(title) > len(person) + 1:
            # (And the possessive left after it: "Kai Budde 's Type 1 Trix", "Bob Maher Jr.'s Oath".)
            return re.sub(r"^(Jr\.?|Sr\.?)?\s*['’]s\s+", "", title[len(person) + 1:])
    return title


def archetype(title):
    """A tournament or community deck's title without its player: "Olle Råde's Erhnamgeddon deck" is "Erhnamgeddon",
    "Psychatog - Antoine Ruel - Pro Tour Los Angeles 2005" is "Psychatog"; None when nothing but the player and words
    like "draft deck" or "finalist" is left (the deck is then named by its contents)."""
    # "8-2 Reid Duke: Jund": a record and the players before the colon.
    t = re.sub(r"^\d+(-\d+)+\s+[^:]*:\s*", "", title)
    t = re.split(r"\s+[-–—]\s+", t)[0]
    t = re.sub(r"^.*?['’]s?(\s+|$|(?=[A-Z]))", "", t) if re.search(r"\w['’]s?(\s|$|[A-Z])", t) else ("" if "," in t else t)
    t = re.sub(r"\.dec$", "", t)
    t = re.sub(r"\s+deck(list)?\s*$", "", t, flags=re.I).strip(" ,.:-")
    if not t or GENERIC.match(t) or re.search(r"\b(19|20)\d\d\b", t):
        return None
    return t


def main():
    fetch = Fetcher("dl-mtgwiki", delay=1.0)
    pool = Pool()
    titles = pages(fetch)
    print(f"{len(titles)} pages with decks")
    kinds, unknown, written = collections.Counter(), collections.Counter(), 0
    for title in titles:
        text = fetch.get(f"{PAGE}{urllib.parse.quote(title.replace(' ', '_'))}?action=raw")
        year = (re.search(r"\b(199\d|20[0-2]\d)\b", title) or re.search(r"date\s*=\s*[^\n]*?\b(199\d|20[0-2]\d)\b", text) or [None, None])[1]
        kind = "tournament" if TOURNAMENT.search(title) else "precon" if PRECON.search(title) else "community"
        # A player's own page ("Wyatt Darby", its infobox a player's): the decks keep the page as their source, but neither
        # their names nor their ids say whose page it was.
        player = text.lstrip().startswith("{{Infobox player")
        # (Its infobox's dates are the player's, a birth date among them, not the decks'.)
        if player:
            year = None
        where = "a player's decks" if player else title
        key = "player-" + hashlib.sha1(title.encode("utf-8")).hexdigest()[:8] if player else title
        # Who the page links to by a name of two or more words that isn't a card's: the players its decks may be titled by.
        people = sorted({m.strip() for m in re.findall(r"\[\[([^\]|#]+)", text)
                         if len(m.split()) >= 2 and pool.resolve(m.strip()) is None}, key=len, reverse=True)
        for n, (deck_title, main_, side) in enumerate(decks_in(text)):
            if sum(e["count"] for e in main_) < 40:
                continue
            tags = [kind, "source:mtgwiki"] + (["netdeck"] if kind != "precon" else []) + (["year:" + year] if year else [])
            if re.search(r"commander", title + deck_title, re.I) and sum(e["count"] for e in main_) >= 98:
                tags += ["commander", "singleton"]
            # Players' names are left out of tournament and community decks' names: the archetype, or what's in the deck.
            label = deck_title if kind == "precon" else archetype(unnamed(deck_title, people))
            if label is None:
                label = describe(pool, main_, None, colors_of(pool, [{"name": pool.resolve(e["name"]) or e["name"]} for e in main_]))
            deck = build(pool, slug(f"{key}-{n}-{label}")[:100], f"{label} ({where})", main_, side, tags=tags,
                         source={"site": "mtgwiki", "url": PAGE + urllib.parse.quote(title.replace(" ", "_")), "event": title if kind == "tournament" else None,
                                 "date": year},
                         notes=f"From the mtg.wiki page {title}.")
            save(deck, "mtgwiki")
            written += 1
            kinds[kind] += 1
            unknown.update(deck["unknown"])
    print(f"{written} decks: {dict(kinds)}")
    print(f"{len(unknown)} names not in the pool, most common: {unknown.most_common(25)}")


if __name__ == "__main__":
    main()

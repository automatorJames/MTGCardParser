"""Makes MTGWorld.Server/Cup/decks.json: the decks that others bring to the shops' tournaments, and those for sale ready made.

They come from cup_decks.txt, which is written by hand, and from cup_library.txt, which picks them out of the deck library of the Magic database. For
each this finds the sets between which every card of it is legal, asking a running server of the world, and says what is wrong with those that never are.

python -I -X utf8 tools/world/cup_decks.py http://localhost:5448
"""
import collections
import json
import pathlib
import sys
import urllib.request

import pyodbc

HERE = pathlib.Path(__file__).parent
SERVER = HERE.parent.parent / 'MTGWorld.Server'
BASICS = {b for x in ('Plains', 'Island', 'Swamp', 'Mountain', 'Forest') for b in (x, 'Snow-Covered ' + x)}
# Those with rules of their own: the calendar has more sets than are ready to come out.
SETS = [x['set'] for x in json.loads((SERVER / 'Cup/formats.json').read_text(encoding='utf8'))['periods']]

db = pyodbc.connect('Driver={ODBC Driver 17 for SQL Server};Server=localhost;Database=Magic;Trusted_Connection=yes;TrustServerCertificate=yes')
prices = {r[0]: r[1] for r in db.execute('select Name, Price from WorldCardValue')}
costs = {r[0]: (r[1] or '', r[2] or '') for r in db.execute('select Name, ManaCost, Types from Card')}
formats = [json.load(urllib.request.urlopen(f'{sys.argv[1]}/api/world/formats/{n}')) for n in range(len(SETS))]
legal = [set(x['legal']) for x in formats]
one = [set(x['restricted']) | set(x['legends']) for x in formats]


def wrong(deck, n):
    """The cards a tournament would refuse while so many sets are out."""
    count = collections.Counter()
    for part in ('main', 'side'):
        for name, k in deck.get(part, {}).items():
            count[name] += k
    return {x: k for x, k in count.items() if x not in BASICS and k > (0 if x not in legal[n] else 1 if x in one[n] else 4)}


def written():
    deck = None
    for line in (HERE / 'cup_decks.txt').read_text(encoding='utf8').splitlines():
        if line.startswith('@'):
            kind, first, name, word = (x.strip() for x in line[1:].split('|'))
            deck = dict(name=name, kind=kind, word=word, first=SETS.index(first))
            yield deck
        elif line and not line.startswith('#'):
            part = 'side' if line.startswith('Side:') else 'main'
            deck[part] = {x.split(' ', 1)[1].strip(): int(x.split(' ', 1)[0]) for x in line.removeprefix('Side:').strip().split('; ')}


def picked():
    for line in (HERE / 'cup_library.txt').read_text(encoding='utf8').splitlines():
        if not line or line.startswith('#'):
            continue
        number, kind, name, word, *swaps = (x.strip() for x in line.split(' | '))
        swap = dict(x.split(' = ') for x in swaps[0].split('; ')) if swaps else {}
        deck = dict(name=name, kind=kind, word=word, first=0, main=collections.Counter(), side=collections.Counter())
        for card, count, section in db.execute('select coalesce(c.Name, d.Name), d.Count, d.Section from DeckCard d left join Card c on c.CardId = d.CardId where d.DeckId = ?', int(number)):
            # A theme deck is the sixty cards of its box: some that were sold later had a sideboard, which the shops' ones do without.
            if not (section and kind == 'theme'):
                deck['side' if section else 'main'][swap.get(card, card)] += count
        # Some wrote down more than the fifteen that are allowed.
        while (over := sum(deck['side'].values()) - 15) > 0:
            name = list(deck['side'])[-1]
            deck['side'][name] = max(0, deck['side'][name] - over)
            deck['side'] += collections.Counter()
        yield deck


out, fine = [], True
for deck in [*written(), *picked()]:
    size, beside = sum(deck['main'].values()), sum(deck.get('side', {}).values())
    span = [n for n in range(deck['first'], len(SETS)) if not wrong(deck, n)]
    if size < 60 or beside > 15 or not span or [x for x in deck['main'] if x not in prices and x not in BASICS]:
        best = min(range(deck['first'], len(SETS)), key=lambda n: len(wrong(deck, n)))
        print('!!', deck['name'], size, beside, SETS[best], wrong(deck, best))
        fine = False
        continue
    # Written for one time: what is legal again much later, by a core set, isn't offered then.
    last = next((n - 1 for n in range(span[0], len(SETS)) if n not in span), len(SETS) - 1)
    colors = ''.join(c for c in 'WUBRG' if any('{' + c + '}' in costs.get(x, ('', ''))[0] for x in deck['main']))
    price = sum(prices.get(x, 0) * k for x, k in deck['main'].items() if x not in BASICS)
    out.append((span[0], last, price, {k: v for k, v in dict(name=deck['name'], kind=deck['kind'], word=deck['word'], colors=colors, first=SETS[span[0]], last=SETS[last],
        main=dict(sorted(deck['main'].items())), side=dict(sorted(deck.get('side', {}).items()))).items() if v}))
names = collections.Counter(x[3]['name'] for x in out)
print('twice:', [x for x, k in names.items() if k > 1])
for n, key in enumerate(SETS):
    for kind in ('theme', 'tuned'):
        print(f'{n:2} {key:12} {kind}', sorted(x[2] for x in out if x[0] <= n <= x[1] and x[3]['kind'] == kind))
if '-v' in sys.argv:
    for a, b, price, x in out:
        print(a, b, price, x['name'], x['colors'])
if fine:
    out.sort(key=lambda x: (x[0], x[3]['kind'], x[3]['name']))
    names = [x[3]['name'] for x in out]
    assert len(set(names)) == len(names), sorted({n for n in names if names.count(n) > 1})
    (SERVER / 'Cup/decks.json').write_text('[\n' + ',\n'.join('  ' + json.dumps(x[3], ensure_ascii=False) for x in out) + '\n]\n', encoding='utf8', newline='\n')
    print(len(out), 'decks')

"""Overrides against the lowering rules' own reading, in one place. Run from the repository root, with lowerstay running (stay.sh).

  settle.py lines OUT.tsv               every overridden line as card, types, text: what lowerstay reads beside the corpus
  settle.py diff BASE.jsonl             after a build: lowers again, and prints every corpus line that differs from BASE
  settle.py exact                       after a build: lowers again, and retires every override the rules reproduce exactly
  settle.py near [FROM TO] [text]       overridden lines the rules read completely but differently, smallest difference first
  settle.py swap                        plays the engine tests with the rules' reading in place of all of those; prints whose tests pass
  settle.py play                        plays each of those lines both ways and without it, no test needed; prints which play alike
  settle.py take "Card" ["Card|start of the line" ...]    retires those overrides that the rules read completely (read them and play them first)

After exact and take, the engine tests' cards are written from the corpus lowered with the overrides that are left.
"""
import collections, glob, json, os, re, shutil, subprocess, sys, time

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
STAY, NOW = 'C:/tmp/cov/stay', 'C:/tmp/cov/now'
BUILD = ROOT.replace('\\', '/') + '/ConsoleUtility/bin/Release/net10.0'
FIXTURE = os.path.join(ROOT, 'MTGEngine.Tests', 'Cards', 'cards.jsonl')
CORPUS = 'C:/Users/James/source/forge-study/lower-r15/rules.jsonl'


def override_files():
    return sorted(glob.glob(os.path.join(ROOT, 'MTGRulesIR', 'Overrides', 'line-overrides*.jsonl')), key=lambda f: int(re.search(r'(\d+)\.jsonl', f)[1]) if re.search(r'-(\d+)\.jsonl', f) else 0)


def overrides():
    """The override in force for each (card, text), lower case: a later batch is over an earlier one."""
    out = {}
    for f in override_files():
        for l in open(f, encoding='utf-8-sig'):
            if l.strip()[:1] == '{':
                d = json.loads(l)
                out[(d['Card'].lower(), d['Text'].lower())] = d['Abilities']
    return out


def again():
    """The current Release build's rules on the cards lowerstay has read."""
    if not os.path.exists(STAY + '/ready.txt'):
        sys.exit("lowerstay isn't running: start tools/coverage/stay.sh in the background")
    # The build's copy of the overrides is only as new as the build.
    copied = os.path.join(BUILD, 'Overrides')
    for f in glob.glob(copied + '/*.jsonl'):
        if not os.path.exists(os.path.join(ROOT, 'MTGRulesIR', 'Overrides', os.path.basename(f))):
            os.unlink(f)
    for f in override_files():
        shutil.copy2(f, copied)
    if os.path.exists(STAY + '/answer.txt'):
        os.unlink(STAY + '/answer.txt')
    began = time.time()
    open(STAY + '/ask.part', 'w', encoding='utf-8').write(f'{BUILD}\n{NOW}\n')
    os.replace(STAY + '/ask.part', STAY + '/ask.txt')
    while not os.path.exists(STAY + '/answer.txt'):
        if time.time() - began > 180 or not os.path.exists(STAY + '/ready.txt'):
            sys.exit('lowerstay gave no answer')
        time.sleep(0.1)
    said = open(STAY + '/answer.txt', encoding='utf-8').read().strip().split('\n')
    if said[-1] != 'done':
        sys.exit(said[-1][:1500])
    print(f'lowered again in {time.time() - began:.1f}s')


def made():
    """The rules' own reading of every overridden line, without what its reminder text became, which the engine skips."""
    out = {}
    for l in open(NOW + '/lines.jsonl', encoding='utf-8'):
        d = json.loads(l)
        for x in d['Lines']:
            reminders = x.get('Reminders') or []
            out[(d['Name'].lower(), x['Text'].lower())] = [a for i, a in enumerate(x['Abilities']) if i not in reminders]
    return out


def loose(n):
    """A record without differences of notation: how a reference is worded, unused binding names, a condition written both on the trigger and in its effect, defaults."""
    if isinstance(n, list):
        return [loose(v) for v in n]
    if not isinstance(n, dict):
        return n
    n = {k: v for k, v in n.items() if v not in (None, False, {}, []) and k not in ('Antecedent', 'Vocabulary')}
    if isinstance(n.get('Name'), str):  # names are compared without regard to case
        n['Name'] = n['Name'].strip().lower()
    k = n.get('$kind')
    if k == 'TriggeredAbility' and n.get('If') and isinstance(n.get('Effect'), dict) and n['Effect'].get('$kind') == 'Conditional' and json.dumps(n['Effect'].get('If'), sort_keys=True) == json.dumps(n['If'], sort_keys=True) and not n['Effect'].get('Else'):
        n['Effect'] = n['Effect'].get('Then')
    if k == 'Reference':
        n = {'$kind': k, 'Binding': n.get('Binding'), **({} if n.get('Binding') else {'Text': {'its': 'it', 'itself': 'it'}.get(n.get('Text'), n.get('Text'))})}
    if k == 'PayCost' and (n.get('Player') or {}).get('Kind') == 'You':
        n.pop('Player')
    if k == 'WithCounters' and isinstance(n.get('Counters'), dict):
        n['Counters'] = {'Count': {'$kind': 'Fixed', 'Value': 1}, **n['Counters']}
    return {a: loose(v) for a, v in n.items()}


def key(n):
    n = loose(n)
    used = set(re.findall(r'"\$kind": "Reference", "Binding": "(#\d+)"', json.dumps(n)))
    names = {}

    def walk(x):
        if isinstance(x, dict):
            return {k: (names.setdefault(v, len(names)) if k == 'Binding' else walk(v)) for k, v in sorted(x.items()) if not (k == 'Binding' and v not in used)}
        return [walk(v) for v in x] if isinstance(x, list) else x
    return json.dumps(walk(n), sort_keys=True)


def abouts(n):
    """Whether each reference is one whose wording the engine reads ("that card", "the chosen ones"), in order."""
    if isinstance(n, dict):
        own = [n.get('Antecedent') is None or (n.get('Text') or '').startswith('that') or n.get('Text') in ('it', 'its', 'they', 'them', 'their')] if n.get('$kind') == 'Reference' else []
        return own + [r for _, v in sorted(n.items()) for r in abouts(v)]
    return [r for v in n for r in abouts(v)] if isinstance(n, list) else []


def unnamed(n):
    """Words the record leaves without their vocabulary, which key() ignores and the engine reads: a "Land" that isn't said to be a card type matches nothing. "Those" with no filter at all, not even an empty one, is a fault too."""
    if isinstance(n, dict):
        word = n.get('Quality', n.get('Value'))
        own = {word} if isinstance(word, str) and not n.get('Vocabulary') else set()
        if n.get('$kind') == 'ObjectSelector' and n.get('Quantifier') == 'Those' and n.get('Filter') is None:
            own.add('no filter')
        return own.union(*(unnamed(v) for v in n.values()))
    return set().union(*(unnamed(v) for v in n)) if isinstance(n, list) else set()


def vocabularies(n):
    """Which vocabulary each word of the record is said to be of. The engine reads it: "TheCopy" of one means the copy just made, of another nothing."""
    if isinstance(n, dict):
        word = n.get('Quality', n.get('Value'))
        own = {(word, n['Vocabulary'])} if isinstance(word, str) and n.get('Vocabulary') else set()
        return own.union(*(vocabularies(v) for v in n.values()))
    return set().union(*(vocabularies(v) for v in n)) if isinstance(n, list) else set()


def otherwise(a, b):
    """The words two records both have, each with a vocabulary, but not the same one."""
    a, b = vocabularies(a), vocabularies(b)
    return {w for w, _ in a} & {w for w, _ in b} & {w for w, _ in a ^ b} if a != b else set()


def complete(a):
    return '"Opaque' not in json.dumps(a)


def said(n):
    """A record shortly, for reading."""
    if isinstance(n, list):
        return '[' + ', '.join(said(x) for x in n) + ']'
    if not isinstance(n, dict):
        return str(n)
    n = {k: v for k, v in n.items() if v not in (None, [], {}, False) and k not in ('Vocabulary', 'Antecedent')}
    k = n.pop('$kind', '')
    if k == 'Fixed':
        return str(n.get('Value'))
    if k == 'Reference':
        return f"ref:{n.get('Binding')}/{n.get('Text')}"
    if k == 'PlayerSelector' and set(n) == {'Kind'}:
        return n['Kind']
    if set(n) in ({'Value', 'Negated'}, {'Quality'}, {'Value'}, {'Quality', 'Negated'}):
        return ('non' if n.get('Negated') else '') + str(n.get('Quality', n.get('Value')))
    return k + '(' + ', '.join(f'{a}={said(v)}' for a, v in n.items()) + ')'


def difference(a, b, width=420):
    a, b = said(a), said(b)
    i = 0
    while i < min(len(a), len(b)) and a[i] == b[i]:
        i += 1
    j = 0
    while j < min(len(a), len(b)) - i and a[-1 - j] == b[-1 - j]:
        j += 1
    i = max(0, i - 40)
    return len(a) + len(b) - 2 * (i + j), a[i:len(a) - j][:width], b[i:len(b) - j][:width]


def differing():
    O, M = overrides(), made()
    return {k: (O[k], M[k]) for k in O if k in M and complete(M[k]) and key(O[k]) != key(M[k])}


def remove(gone):
    rows = 0
    for f in override_files():
        lines = open(f, 'rb').read().splitlines(True)
        kept = []
        for l in lines:
            t = l.decode('utf-8-sig').strip()
            if t[:1] == '{' and ((d := json.loads(t))['Card'].lower(), d['Text'].lower()) in gone:
                rows += 1
            else:
                kept.append(l)
        if len(kept) != len(lines):
            open(f, 'wb').write(b''.join(kept))
    print(len(gone), 'lines retired,', rows, 'rows')
    for card in sorted({k[0] for k in gone}):
        print('  ', card)
    if gone:
        again()
        refresh({k[0] for k in gone})
        # A reading can be complete and still be one the engine doesn't play: this count must not go down.
        subprocess.run(['dotnet', BUILD + '/ConsoleUtility.dll', 'interpret', NOW + '/rules.jsonl', NOW], check=True, stdout=subprocess.DEVNULL)
        print('now:', open(NOW + '/interpret-report.txt', encoding='utf-8-sig').readline().strip(), '\nbefore:', open(os.path.dirname(CORPUS) + '/interpret-report.txt', encoding='utf-8-sig').readline().strip())


def refresh(cards):
    """The engine tests' records of these cards, from the corpus as just lowered; cards not among the tests are added."""
    names = [d['Name'] for d in map(json.loads, open(NOW + '/rules.jsonl', encoding='utf-8')) if d['Name'].lower() in cards or any(x.lower() in cards for x in d['Name'].split(' // '))]
    subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(ROOT, 'tools', 'add_test_cards.py'), NOW + '/rules.jsonl', *names], check=True)


def lines(out):
    types = {}
    for l in open(CORPUS, encoding='utf-8'):
        d = json.loads(l)
        for face in (d, d.get('Back') or {}):
            for n in {d['Name'].lower(), (face.get('Name') or '').lower()}:
                types.setdefault(n, face.get('Types') or d.get('Types') or '')
    rows = []
    for f in override_files():
        for l in open(f, encoding='utf-8-sig'):
            if l.strip()[:1] == '{':
                d = json.loads(l)
                rows.append(f"{d['Card']}\t{types.get(d['Card'].lower(), '')}\t{d['Text']}\n")
    rows = list(dict.fromkeys(rows))
    open(out, 'w', encoding='utf-8', newline='\n').writelines(rows)
    print(len(rows), 'overridden lines')


def diff(base):
    again()
    old = {}
    for l in open(base, encoding='utf-8'):
        old[json.loads(l)['Name']] = l
    n = 0
    for l in open(NOW + '/rules.jsonl', encoding='utf-8'):
        d = json.loads(l)
        if old.get(d['Name']) == l:
            continue
        o = json.loads(old[d['Name']]) if d['Name'] in old else {}
        for f, g in ((o, d), (o.get('Back') or {}, d.get('Back') or {})):
            for x, y in zip(f.get('Lines') or [], g.get('Lines') or []):
                if key(x['Abilities']) != key(y['Abilities']):
                    n += 1
                    _, a, b = difference(x['Abilities'], y['Abilities'], 700)
                    print('*', d['Name'], '|', y['Text'][:300], '\n   -', a, '\n   +', b)
    print(n, 'lines changed')


def exact():
    again()
    O, M = overrides(), made()
    same = {k for k in O if k in M and complete(M[k]) and key(O[k]) == key(M[k]) and abouts(O[k]) == abouts(M[k])}
    lacking = {k: words for k in same if (words := unnamed(M[k]) - unnamed(O[k]))}
    for k, words in lacking.items():
        print('kept, the rules leave a word without its vocabulary:', k[0], sorted(words))
    other = {k: words for k in same - set(lacking) if (words := otherwise(O[k], M[k]))}
    for k, words in other.items():
        print('kept, a word is of another vocabulary (read it):', k[0], sorted(words))
    remove(same - set(lacking) - set(other))


def near(start=0, end=60, text=None):
    rows = sorted((difference(*v), k) for k, v in differing().items() if text is None or re.search(text, k[1]))
    print(len(rows), 'overridden lines read completely but differently')
    for (_, a, b), k in rows[int(start):int(end)]:
        print('*', k[0], '|', k[1][:260], '\n   O', a, '\n   G', b)


def swap():
    D = differing()
    tests = os.path.join(ROOT, 'MTGEngine.Tests', 'bin', 'Debug', 'net10.0')
    copy = 'C:/tmp/cov/tt'
    shutil.rmtree(copy, ignore_errors=True)
    shutil.copytree(tests, copy)
    out, put = [], set()
    for l in open(FIXTURE, encoding='utf-8'):
        d = json.loads(l)
        for face in (d, d.get('Back') or {}):
            for x in face.get('Lines') or []:
                for n in {d['Name'].lower(), (face.get('Name') or '').lower()}:
                    if (n, x['Text'].lower()) in D:
                        x['Abilities'] = D[(n, x['Text'].lower())][1]
                        put.add((n, x['Text'].lower()))
        out.append(json.dumps(d, ensure_ascii=False) + '\n')
    open(copy + '/Cards/cards.jsonl', 'w', encoding='utf-8', newline='\n').writelines(out)
    log = subprocess.run(['dotnet', 'test', 'MTGEngine.Tests.dll'], cwd=copy, capture_output=True, text=True, encoding='utf-8', errors='replace').stdout
    ran = re.search(r'(Passed|Failed)!.*Total: +\d+', log)
    if not ran:
        sys.exit('the tests did not run:\n' + log[-1500:])
    print(len(D), 'lines differ,', len(put), 'of them on test cards;', ran[0])
    names = {k[0] for k in put}
    says = lambda n, body: any('"' + x + '"' in body for x in (n, n.split(' // ')[0]))
    # Which cards each test names; a card named outside any test method (a constant, a helper) counts for every test of its file.
    methods, files = collections.defaultdict(str), {}
    for f in glob.glob(os.path.join(ROOT, 'MTGEngine.Tests', '*.cs')):
        t = open(f, encoding='utf-8-sig').read()
        cls = re.search(r'class (\w+)', t)
        starts = list(re.finditer(r'\n    (?:\[[^\n]*\]\s*)*public (?:async )?(?:void|Task) (\w+)\(', t))
        shared = t
        for m, following in zip(starts, starts[1:] + [None]):
            body = t[m.start():following.start() if following else len(t)]
            methods[(cls[1] if cls else '', m[1])] += body.lower()
            shared = shared.replace(body, '')
        files[cls[1] if cls else ''] = {n for n in names if says(n, shared.lower())}
    failed = set()
    for full, args in set(re.findall(r'^  Failed ([\w.+]+)(\(.*?\))? \[', log, re.M)):
        cls, method = full.split('.')[-2:]
        body, args = methods.get((cls, method), ''), args.lower()
        named = {n for n in names if n.split(' // ')[0] in args} or {n for n in names if says(n, body)}
        failed |= named | files.get(cls, set()) | ({n for n in names if n.split(',')[0].split(' // ')[0] in body} if not named else set())
    tested = {n for n in names if any(says(n, b) for b in methods.values())}
    passed = sorted(k for k in put if k[0] in tested and k[0] not in failed)
    json.dump(passed, open(NOW + '/passed.json', 'w', encoding='utf-8'), ensure_ascii=False)
    print(len(failed), 'cards fail or may;', len(passed), 'lines pass. Read each: a test may not reach the difference.')
    for (_, a, b), k in sorted((difference(*D[k]), k) for k in passed):
        print('*', k[0], '|', k[1][:260], '\n   O', a, '\n   G', b)


def play():
    D = differing()
    cases, rows = [], []
    for l in open(NOW + '/rules.jsonl', encoding='utf-8'):
        d = json.loads(l)
        for face in (d, d.get('Back') or {}):
            for i, x in enumerate(face.get('Lines') or []):
                k = next((k for n in (d['Name'].lower(), (face.get('Name') or '').lower()) if (k := (n, x['Text'].lower())) in D), None)
                if k is None:
                    continue
                kept = x['Abilities']
                for abilities in (D[k][0], D[k][1], []):
                    x['Abilities'] = abilities
                    # (A back face is played as a card of its own.)
                    rows.append(json.dumps(face if face is not d else {**d, 'Back': None}, ensure_ascii=False) + '\n')
                x['Abilities'] = kept
                cases.append(k)
    open(NOW + '/triples.jsonl', 'w', encoding='utf-8', newline='\n').writelines(rows)
    began = time.time()
    subprocess.run(['dotnet', BUILD + '/ConsoleUtility.dll', 'playdiff', NOW + '/triples.jsonl', NOW + '/played.txt'], check=True)
    print(f'{len(cases)} lines played in {time.time() - began:.0f}s')
    results = [l.rstrip('\n').split('\t') for l in open(NOW + '/played.txt', encoding='utf-8-sig')]
    json.dump([[*k, r[1]] for k, r in zip(cases, results)], open(NOW + '/played.json', 'w', encoding='utf-8'), ensure_ascii=False)
    for kind in ('same', 'different', 'unreached'):
        print('==', kind)
        for k, r in zip(cases, results):
            if r[1] == kind:
                print('*', k[0], '|', k[1][:200], '\n   ', ' '.join(r[2:])[:400])
                if kind == 'same':
                    _, a, b = difference(*D[k])
                    print('   O', a, '\n   G', b)


def take(*cards):
    D, gone = differing(), set()
    for card in cards:
        name, _, start = card.lower().partition('|')
        mine = {k for k in D if k[0] == name and k[1].startswith(start)}
        if not mine:
            print('nothing to take for', card)
        elif len(mine) > 1 and not start:  # one line's reading was judged, and the card's others may be wrong
            print(f'{card} has {len(mine)} lines, name one as "Card|start of the line":', *(k[1][:70] for k in mine), sep='\n    ')
        else:
            gone |= mine
    remove(gone)


if __name__ == '__main__':
    if len(sys.argv) < 2 or sys.argv[1] not in ('lines', 'diff', 'exact', 'near', 'swap', 'play', 'take'):
        sys.exit(__doc__)
    globals()[sys.argv[1]](*sys.argv[2:])

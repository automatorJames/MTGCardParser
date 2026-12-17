"""IR lints: lowered lines whose IR can't be what the text says, found without running anything.

Usage: python tools/irlint.py rules.jsonl [out.txt]

Each rule names a shape that's always (or nearly always) a lowering mistake. Output groups the hits by rule,
with the card, the line and a short reason; a final tally counts hits per rule.
"""
import collections
import json
import re
import sys

NUMBER_WORDS = {
    'one': 1, 'two': 2, 'three': 3, 'four': 4, 'five': 5, 'six': 6, 'seven': 7, 'eight': 8, 'nine': 9, 'ten': 10,
    'eleven': 11, 'twelve': 12, 'thirteen': 13, 'fifteen': 15, 'twenty': 20, 'twice': 2, 'thrice': 3,
}
CARD_TYPES = ['artifact', 'battle', 'creature', 'enchantment', 'instant', 'land', 'planeswalker', 'sorcery']
KEYWORDS = ['flying', 'first strike', 'double strike', 'deathtouch', 'haste', 'hexproof', 'indestructible', 'lifelink',
            'menace', 'reach', 'trample', 'vigilance', 'defender', 'flash', 'shroud', 'ward', 'prowess']


def walk(node):
    """Every dict in the IR, depth first."""
    if isinstance(node, dict):
        yield node
        for value in node.values():
            yield from walk(value)
    elif isinstance(node, list):
        for value in node:
            yield from walk(value)


def strip_text(text):
    """The line's text without reminder text, quoted abilities and mana symbols."""
    text = re.sub(r'\([^)]*\)', ' ', text)
    text = re.sub(r'\{[^}]*\}', ' ', text)
    return text


def unquoted(text):
    return re.sub(r'"[^"]*"', ' ', text)


def ir_numbers(abilities):
    """Every number the IR states: fixed values, counts, P/T changes, loyalty costs."""
    found = set()
    for node in walk(abilities):
        for key, value in node.items():
            if isinstance(value, bool):
                continue
            if isinstance(value, int):
                found.add(abs(value))
            elif isinstance(value, str) and re.fullmatch(r'[+-]?\d+', value):
                found.add(abs(int(value)))
    return found


def ir_strings(abilities):
    """Every string the IR states, list items included (Keywords: ["Flying"], Types: ["Creature"])."""
    found = set()
    for node in walk(abilities):
        for value in node.values():
            if isinstance(value, str):
                found.add(value.lower())
            elif isinstance(value, list):
                found.update(v.lower() for v in value if isinstance(v, str))
    return found


WORD_VALUES = {'two': 2, 'three': 3, 'four': 4, 'five': 5, 'twice': 2, 'double': 2, 'thrice': 3, 'triple': 3}


def word_numbers(strings):
    """Numbers the IR says in words ("Two", "UpToTwo", "Twice", "DoubleDamage")."""
    found = set()
    for value in strings:
        for word, number in WORD_VALUES.items():
            if word in value:
                found.add(number)
    return found


def lint(card, line, hits):
    name, types = card['Name'], card.get('Types', '')
    text, abilities = line.get('Text', ''), line.get('Abilities') or []
    if not abilities or not line.get('FullyLowered'):
        return
    spell = any(t in types for t in ('Instant', 'Sorcery')) and not any(t in types for t in ('Creature', 'Artifact', 'Enchantment', 'Land', 'Planeswalker', 'Battle'))
    nodes = list(walk(abilities))

    # 1. A spell (instant or sorcery) granting itself an ability: it's gone once it resolves (Make Mischief's Devil).
    if spell:
        for node in nodes:
            if node.get('$kind') == 'GrantAbility' and (node.get('Objects') or {}).get('$kind') == 'Self':
                hits['spell-grants-itself'].append((name, line['Line'], text, 'GrantAbility to Self on an instant or sorcery'))
                break

    # 2. "Create ... token ... it has / with "<ability>"": the token spec carries the quoted ability.
    unreminded = re.sub(r'\([^)]*\)', ' ', text)
    unreminded = re.sub(r'emblem with "[^"]*"', ' ', unreminded)
    # "lands you control have "{t}: create a treasure token."": the quoted ability makes the token, it isn't on one.
    unreminded = re.sub(r'have "[^"]*create[^"]*"', ' ', unreminded)
    if re.search(r'token', unreminded) and re.search(r'(it has|with|they have|have) "', unreminded):
        specs = [n for n in nodes if n.get('$kind') == 'TokenSpec']
        if specs and not any(s.get('Abilities') for s in specs):
            granted = any(n.get('$kind') == 'GrantAbility' for n in nodes)
            rule = 'token-ability-granted-separately' if granted else 'token-missing-quoted-ability'
            hits[rule].append((name, line['Line'], text, 'quoted ability granted by a separate step' if granted else 'quoted ability not on any TokenSpec'))

    # 3. A number in the text the IR never states ("deals 3 damage" lowered with 2).
    plain = unquoted(strip_text(text))
    numbers = set()
    for match in re.finditer(r'(?<![+\-/\w])(\d+)(?![/\w])', plain):
        numbers.add(int(match.group(1)))
    for word, value in NUMBER_WORDS.items():
        if re.search(rf'\b{word}\b', plain):
            numbers.add(value)
    numbers.discard(1)  # "a"/"one" is everywhere implicit
    numbers.discard(0)
    stated = ir_numbers(abilities) | word_numbers(ir_strings(abilities))
    missing = sorted(n for n in numbers if n not in stated)
    if missing:
        hits['number-not-in-ir'].append((name, line['Line'], text, f'text says {missing}, IR has {sorted(stated)[:12]}'))

    # 4. "target <type>" whose type the IR never names (target artifact lowered as creature).
    strings = ir_strings(abilities)
    for match in re.finditer(r'(?<!that )\btarget (?!this )(?:[a-z]+ )?(' + '|'.join(CARD_TYPES) + r')\b', plain):
        if match.group(1) not in strings:
            hits['target-type-not-in-ir'].append((name, line['Line'], text, f'"{match.group(0)}" but no {match.group(1)} in IR'))
            break

    # 5. "gains/has/gets ... <keyword>" whose keyword the IR never names.
    for match in re.finditer(r'\b(?:gains?|has|have|gets?|with)\b[^.;]*?\b(' + '|'.join(KEYWORDS) + r')\b', re.sub(r'as though (it|they) had flash', ' ', plain)):
        keyword = match.group(1).replace(' ', '')
        if keyword not in {s.replace(' ', '') for s in strings}:
            hits['keyword-not-in-ir'].append((name, line['Line'], text, f'"{match.group(1)}" not in IR'))
            break


def main():
    path = sys.argv[1]
    out = open(sys.argv[2], 'w', encoding='utf-8') if len(sys.argv) > 2 else sys.stdout
    hits = collections.defaultdict(list)
    for raw in open(path, encoding='utf-8'):
        card = json.loads(raw)
        for line in card.get('Lines', []):
            lint(card, line, hits)
    for rule in sorted(hits):
        print(f'== {rule} ({len(hits[rule])})', file=out)
        for name, number, text, why in hits[rule]:
            print(f'{name} #{number}: {why} | {text[:160]}', file=out)
    print('== tally', file=out)
    for rule in sorted(hits):
        print(f'{len(hits[rule]):6} {rule}', file=out)


if __name__ == '__main__':
    main()

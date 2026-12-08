"""Adds named cards to the engine tests' fixture (MTGEngine.Tests/Cards/cards.jsonl), keeping the cards already there: add_test_cards.py <rules.jsonl> <name> [<name> ...]

Cards with no rules text (vanilla creatures) aren't in the corpus; they come from decks/vanilla.jsonl, which the
ConsoleUtility "vanilla" command writes from the card database.
"""
import json, os, subprocess, sys

source, *names = sys.argv[1:]
fixture = os.path.join(os.path.dirname(__file__), '..', 'MTGEngine.Tests', 'Cards', 'cards.jsonl')
vanilla = os.path.join(os.path.dirname(__file__), '..', 'decks', 'vanilla.jsonl')
with open(fixture, encoding='utf-8') as f:
    existing = [json.loads(line)['Name'] for line in f if line.strip()]
known = {n.lower() for n in existing}
wanted = existing + [n for n in names if n.lower() not in known]
# The names go by file: the fixture's list is longer than a command line may be.
listed = fixture + '.names'
with open(listed, 'w', encoding='utf-8') as f:
    f.write('\n'.join(wanted) + '\n')
try:
    also = ['--also=' + vanilla] if os.path.exists(vanilla) else []
    subprocess.run([sys.executable, os.path.join(os.path.dirname(__file__), 'extract_test_cards.py'), source, fixture, *also, '@' + listed], check=True)
finally:
    os.unlink(listed)

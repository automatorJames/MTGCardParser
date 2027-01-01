"""Downloads card art for the duel GUI from Scryfall and writes the card catalog the client reads.

Usage: sync_card_art.py <names>... [--root DIR] [--workers N] [--limit N] [--no-images] [--original-only] [--min-free-gb N]

Each <names> argument is a corpus file: a .jsonl of card rules (the "Name" of each line, as rules.jsonl and
decks/vanilla.jsonl have) or a .txt with one card name a line. For every card it picks the original printing (the
earliest paper, non-promo, non-digital printing in a regular set type) from Scryfall's default_cards bulk file and
downloads each face's art crop and large scan; then the same for every other printing of the card (paper, English,
regular set types, promos and variants included), so a deck can show the art of the set it's built from:

  <root>/art/<scryfall-id>[-b].jpg      art crop, for our own card frame
  <root>/scans/<scryfall-id>[-b].jpg    large scan (672x936), for the zoom preview
  <root>/symbols/<name>.svg             mana and other symbols, with symbols.json mapping "{W}" to its file
  <root>/catalog.json                   card name -> printing, artist and per-face text, art and scan paths, and
                                        "versions": every printing (id, set, number, date, rarity, frame, flags)
  <root>/missing.txt                    corpus names Scryfall has no card for

Resumable: files already on disk are skipped, so a rerun downloads only what's missing. Downloading stops (cleanly,
resumable) when the disk's free space falls below --min-free-gb. The default root is
%LocalAppData%/MTGDuel/assets. Run with -I -X utf8.
"""

import argparse
import concurrent.futures
import shutil
import gzip
import json
import os
import re
import sys
import threading
import time
import urllib.error
import urllib.request

API = "https://api.scryfall.com"
HEADERS = {"User-Agent": "MTGDuelArtSync/0.1", "Accept": "application/json;q=0.9,*/*;q=0.8"}
# Sets whose printings never represent a card: joke sets, tokens, oversized and memorabilia, digital-only.
SKIPPED_SET_TYPES = {"funny", "token", "memorabilia", "minigame", "alchemy", "treasure_chest", "vanguard", "planechase", "archenemy"}
# Layouts that aren't a playable card's: art cards ("Mountain // Mountain" in an Art Series), Jumpstart front cards, tokens, emblems.
NOT_CARD_LAYOUTS = {"art_series", "token", "double_faced_token", "emblem", "front_card"}
TWO_IMAGE_LAYOUTS = {"transform", "modal_dfc", "double_faced_token", "reversible_card", "art_series"}


class RateLimiter:
    """At most `rate` requests a second across threads."""

    def __init__(self, rate):
        self.interval = 1.0 / rate
        self.lock = threading.Lock()
        self.next = time.monotonic()

    def wait(self):
        with self.lock:
            now = time.monotonic()
            at = max(now, self.next)
            self.next = at + self.interval
        if at > now:
            time.sleep(at - now)


def fetch(url, limiter, attempts=5):
    for attempt in range(attempts):
        limiter.wait()
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers=HEADERS), timeout=120) as response:
                return response.read()
        except urllib.error.HTTPError as e:
            if e.code == 404:
                raise
            if attempt == attempts - 1:
                raise
            time.sleep(2 ** attempt * (5 if e.code == 429 else 1))
        except (urllib.error.URLError, TimeoutError, ConnectionError):
            if attempt == attempts - 1:
                raise
            time.sleep(2 ** attempt)


def save(path, data):
    temp = path + ".part"
    with open(temp, "wb") as f:
        f.write(data)
    os.replace(temp, path)


def normalize(name):
    return re.sub(r"\s+", " ", name.strip().lower().replace("’", "'"))


def corpus_names(paths):
    names = []
    for path in paths:
        with open(path, encoding="utf-8") as f:
            for line in f:
                line = line.strip()
                if not line:
                    continue
                if path.endswith(".jsonl"):
                    names.append(json.loads(line)["Name"])
                elif not line.startswith("#"):
                    names.append(line)
    seen = set()
    return [x for x in names if not (normalize(x) in seen or seen.add(normalize(x)))]


def released_rank(card):
    """Sort key: the original printing first; among equals, the plain non-variant printing with the lowest number."""
    number = re.match(r"\d+", card.get("collector_number", "")) or None
    return (card.get("released_at", "9999"), card.get("variation", False), card.get("full_art", False),
            int(number.group()) if number else 1 << 30, card.get("collector_number", ""))


def has_images(card):
    return "image_uris" in card or all("image_uris" in face for face in card.get("card_faces", [{}]))


def regular(card):
    return ("paper" in card.get("games", []) and not card.get("digital") and not card.get("promo")
            and not card.get("oversized") and card.get("set_type") not in SKIPPED_SET_TYPES
            and card.get("image_status") not in ("missing", "placeholder") and has_images(card))


def pick_printings(cards):
    """Oracle id -> the original printing."""
    by_oracle = {}
    for card in cards:
        oracle = card.get("oracle_id") or (card.get("card_faces") or [{}])[0].get("oracle_id")
        if oracle and card.get("lang", "en") == "en" and has_images(card) and card.get("layout") not in NOT_CARD_LAYOUTS:
            by_oracle.setdefault(oracle, []).append(card)
    picked = {}
    for oracle, printings in by_oracle.items():
        candidates = [x for x in printings if regular(x)] or printings
        picked[oracle] = min(candidates, key=released_rank)
    return picked


def sets_of(cards):
    """The sets (code -> name, release date, type) and, per oracle id, the codes of the sets it was printed in, oldest first."""
    sets, printed = {}, {}
    for card in cards:
        # Every set is named (a card printed only in an unusual set falls back to it); only regular paper printings count as printings.
        code = card["set"]
        released = card.get("released_at", "9999")
        known = sets.setdefault(code, {"name": card.get("set_name", code), "released": released, "type": card.get("set_type")})
        known["released"] = min(known["released"], released)
        if card.get("lang", "en") != "en" or "paper" not in card.get("games", []) or card.get("set_type") in SKIPPED_SET_TYPES or card.get("oversized"):
            continue
        oracle = card.get("oracle_id") or (card.get("card_faces") or [{}])[0].get("oracle_id")
        if oracle:
            printed.setdefault(oracle, set()).add(code)
    return sets, {oracle: sorted(codes, key=lambda c: (sets[c]["released"], c)) for oracle, codes in printed.items()}


def printing(card):
    """Whether a printing counts as one of the card's versions: the printings the set filter counts, with images."""
    return (card.get("lang", "en") == "en" and "paper" in card.get("games", []) and card.get("set_type") not in SKIPPED_SET_TYPES
            and not card.get("oversized") and has_images(card) and card.get("image_status") not in ("missing", "placeholder"))


def versions_of(cards):
    """Oracle id -> its printings, oldest first (the plain printing first within a set)."""
    by_oracle = {}
    for card in cards:
        oracle = card.get("oracle_id") or (card.get("card_faces") or [{}])[0].get("oracle_id")
        if oracle and printing(card) and card.get("layout") not in NOT_CARD_LAYOUTS:
            by_oracle.setdefault(oracle, []).append(card)
    return {oracle: sorted(printings, key=released_rank) for oracle, printings in by_oracle.items()}


def version_entry(card):
    """A printing as the catalog lists it: enough to show it, pick it, and print its (SET) number."""
    flags = [x for x in ("promo", "variation", "full_art", "textless") if card.get(x)]
    flags += [x for x in card.get("frame_effects", []) if x in ("showcase", "extendedart", "etched", "inverted")]
    if card.get("border_color") == "borderless":
        flags.append("borderless")
    entry = {"id": card["id"], "set": card["set"], "number": card["collector_number"], "released": card.get("released_at"),
             "rarity": card.get("rarity"), "frame": card.get("frame")}
    if flags:
        entry["flags"] = flags
    if card.get("image_status") == "lowres":
        entry["lowres"] = True
    return entry


def faces_of(card):
    """Per face: its text, and the image uris that show it (the card's own when the faces share one image)."""
    faces = card.get("card_faces") or [card]
    separate = card.get("layout") in TWO_IMAGE_LAYOUTS and all("image_uris" in x for x in faces)
    result = []
    for i, face in enumerate(faces):
        uris = face["image_uris"] if separate else card.get("image_uris") or faces[0].get("image_uris")
        suffix = "" if i == 0 or not separate else "-b" if i == 1 else f"-{i}"
        result.append({
            "name": face.get("name"),
            "manaCost": face.get("mana_cost", ""),
            "typeLine": face.get("type_line", ""),
            "oracleText": face.get("oracle_text", ""),
            "flavorText": face.get("flavor_text"),
            "power": face.get("power"),
            "toughness": face.get("toughness"),
            "loyalty": face.get("loyalty"),
            "defense": face.get("defense"),
            "colors": face.get("colors", card.get("colors", [])),
            "artist": face.get("artist", card.get("artist")),
            "art": f"art/{card['id']}{suffix}.jpg" if (separate or i == 0) else None,
            "scan": f"scans/{card['id']}{suffix}.jpg" if (separate or i == 0) else None,
            "_uris": uris if (separate or i == 0) else None,
        })
    return result


TOKEN_LAYOUTS = {"token", "double_faced_token"}


def tokens_of(cards):
    """
    Token art by token name: one printing for each kind of token (its colors, power and toughness), the newest English
    paper printing with art, as {name: [{colors, power, toughness, typeLine, set, number, art, texts}]}, and the art crops to
    download (url, path under the root). The duel screen draws a token with the art of the kind that matches it best.
    """
    best, texts = {}, {}
    for card in cards:
        if card.get("layout") not in TOKEN_LAYOUTS or card.get("lang", "en") != "en" or card.get("digital"):
            continue
        faces = card.get("card_faces") if card.get("layout") == "double_faced_token" else None
        for index, face in enumerate(faces or [card]):
            uris = face.get("image_uris") or (card.get("image_uris") if faces is None else None)
            if not uris or "art_crop" not in uris or not face.get("name"):
                continue
            colors = face.get("colors") if face.get("colors") is not None else card.get("colors") or []
            key = (face["name"], tuple(sorted(colors)), face.get("power"), face.get("toughness"))
            # Every rules text printed on a token of the kind (a 1/1 white Spirit with flying, and one without), the newest first.
            printed = texts.setdefault(key, {})
            text = face.get("oracle_text") or ""
            printed[text] = max(printed.get(text, ""), card.get("released_at", ""))
            if key not in best or card.get("released_at", "") > best[key][0].get("released_at", ""):
                best[key] = (card, face, index if faces else None, uris)
    tokens, downloads = {}, []
    for (name, colors, power, toughness), (card, face, side, uris) in sorted(best.items(), key=lambda x: (x[0][0], x[0][1], x[0][2] or "", x[0][3] or "")):
        suffix = "" if side is None else f"-{side}"
        art = f"art/tokens/{card['id']}{suffix}.jpg"
        tokens.setdefault(name, []).append({
            "colors": list(colors), "power": power, "toughness": toughness, "typeLine": face.get("type_line", ""),
            "set": card["set"], "number": card["collector_number"], "art": art,
            "texts": sorted(texts[(name, colors, power, toughness)], key=lambda t: texts[(name, colors, power, toughness)][t], reverse=True),
        })
        downloads.append((uris["art_crop"], art))
    return tokens, downloads


def try_save(item, limiter):
    url, path = item
    try:
        save(path, fetch(url, limiter))
        return True
    except Exception as e:  # noqa: BLE001 - one image failing doesn't stop the rest
        print(f"  failed {url}: {e}", flush=True)
        return False


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("names", nargs="+")
    parser.add_argument("--root", default=os.path.join(os.environ.get("LOCALAPPDATA", "."), "MTGDuel", "assets"))
    parser.add_argument("--workers", type=int, default=8)
    parser.add_argument("--rate", type=float, default=10.0, help="image requests a second")
    parser.add_argument("--limit", type=int, default=0, help="only the first N cards (for a trial run)")
    parser.add_argument("--no-images", action="store_true")
    parser.add_argument("--original-only", action="store_true", help="download only each card's original printing; its other versions are still listed")
    parser.add_argument("--min-free-gb", type=float, default=8.0, help="stop downloading when the disk has less free space than this")
    parser.add_argument("--offline", action="store_true", help="rebuild catalog.json and sets.json from the cached bulk file only (no requests, no images)")
    parser.add_argument("--tokens-only", action="store_true", help="only write tokens.json and download the token art, from the cached bulk file")
    args = parser.parse_args()
    if args.offline:
        args.no_images = True
    if args.tokens_only:
        args.offline = True

    root = args.root
    for sub in ("art", "art/tokens", "scans", "symbols", "bulk"):
        os.makedirs(os.path.join(root, sub), exist_ok=True)
    api = RateLimiter(8)

    names = corpus_names(args.names)
    if args.limit:
        names = names[: args.limit]
    print(f"{len(names)} corpus cards", flush=True)

    # The bulk file, downloaded again when Scryfall has a newer one.
    # Scryfall has offered it as one JSON array (download_uri) and as gzipped JSON lines (jsonl_download_uri).
    if args.offline:
        cached = [os.path.join(root, "bulk", x) for x in ("default-cards.jsonl.gz", "default-cards.json")]
        bulk_path = next((x for x in cached if os.path.exists(x)), None)
        if bulk_path is None:
            sys.exit("--offline needs a bulk file already downloaded")
        listing = None
    else:
        listing = json.loads(fetch(f"{API}/bulk-data/default-cards", api))
        uri = listing.get("jsonl_download_uri") or listing["download_uri"]
        bulk_path = os.path.join(root, "bulk", "default-cards" + (".jsonl.gz" if uri.endswith(".jsonl.gz") else ".json"))
    stamp_path = bulk_path + ".updated"
    if listing and (not os.path.exists(bulk_path) or not os.path.exists(stamp_path) or open(stamp_path).read() != listing["updated_at"]):
        print(f"Downloading {uri}", flush=True)
        save(bulk_path, fetch(uri, api))
        with open(stamp_path, "w") as f:
            f.write(listing["updated_at"])
    if bulk_path.endswith(".jsonl.gz"):
        with gzip.open(bulk_path, "rt", encoding="utf-8") as f:
            cards = [json.loads(line) for line in f if line.strip()]
    else:
        with open(bulk_path, encoding="utf-8") as f:
            cards = json.load(f)
    print(f"{len(cards)} printings in default_cards", flush=True)

    tokens, token_art = tokens_of(cards)
    with open(os.path.join(root, "tokens.json"), "w", encoding="utf-8") as f:
        json.dump(tokens, f, ensure_ascii=False, separators=(",", ":"))
    print(f"tokens: {sum(len(x) for x in tokens.values())} kinds of {len(tokens)} names", flush=True)
    if args.tokens_only:
        todo = [(url, os.path.join(root, art)) for url, art in token_art if not os.path.exists(os.path.join(root, art))]
        print(f"{len(token_art)} token images, {len(todo)} to download", flush=True)
        images = RateLimiter(args.rate)
        with concurrent.futures.ThreadPoolExecutor(args.workers) as pool:
            failed = [x for x, ok in zip(todo, pool.map(lambda item: try_save(item, images), todo)) if not ok]
        print(f"done: {len(todo) - len(failed)} downloaded, {len(failed)} failed", flush=True)
        return

    printings = pick_printings(cards)
    versions = versions_of(cards)
    sets, printed_in = sets_of(cards)
    # Full names first, so a card's own name always beats another card's face of the same name; then front faces
    # ("Fire" for "Fire // Ice") and the slash spelling ("Fire/Ice").
    # And a playtest card last of all: one of them has the name of a real card that came later (Pick Your Poison).
    by_name = {}
    for card in sorted(printings.values(), key=lambda c: "playtest" in c.get("promo_types", [])):
        by_name.setdefault(normalize(card["name"]), card)
    for card in printings.values():
        for x in card.get("card_faces", [])[:1]:
            by_name.setdefault(normalize(x["name"]), card)
        if " // " in card["name"]:
            by_name.setdefault(normalize(card["name"].replace(" // ", "/")), card)

    catalog, missing, later = {}, [], []
    downloads = [(url, os.path.join(root, art)) for url, art in token_art]
    for name in names:
        card = by_name.get(normalize(name)) or by_name.get(normalize(name.split(" // ")[0]))
        if card is None:
            missing.append(name)
            continue
        faces = faces_of(card)
        for face in faces:
            uris = face.pop("_uris")
            if uris:
                downloads.append((uris["art_crop"], os.path.join(root, face["art"])))
                downloads.append((uris["large"], os.path.join(root, face["scan"])))
        catalog[name] = {
            "scryfallId": card["id"],
            "oracleId": card.get("oracle_id"),
            "set": card["set"],
            "setName": card.get("set_name"),
            "collectorNumber": card["collector_number"],
            "released": card.get("released_at"),
            "rarity": card.get("rarity"),
            "layout": card.get("layout"),
            "frame": card.get("frame"),
            "borderColor": card.get("border_color"),
            "colors": card.get("colors") or sorted({c for x in faces for c in x["colors"]}),
            "colorIdentity": card.get("color_identity", []),
            "typeLine": card.get("type_line", ""),
            "manaValue": card.get("cmc", 0),
            # Every set it was printed in (paper, English, regular set types), oldest first: the deck builder's set filter.
            "printings": printed_in.get(card.get("oracle_id") or (card.get("card_faces") or [{}])[0].get("oracle_id"), [card["set"]]),
            "faces": faces,
        }
        # Every other printing: listed in the catalog, its images downloaded after the originals'.
        oracle = card.get("oracle_id") or (card.get("card_faces") or [{}])[0].get("oracle_id")
        others = versions.get(oracle, [])
        if others:
            catalog[name]["versions"] = [version_entry(x) for x in others]
            # (The list always: a deck's chosen art and the art picker go by it. A run with --original-only once left it out, and every deck saved after that lost its printings.)
            for other in [] if args.original_only else others:
                for face in faces_of(other):
                    uris = face["_uris"]
                    if uris:
                        later.append((uris["art_crop"], os.path.join(root, face["art"])))
                        later.append((uris["large"], os.path.join(root, face["scan"])))

    with open(os.path.join(root, "catalog.json"), "w", encoding="utf-8") as f:
        json.dump(catalog, f, ensure_ascii=False, separators=(",", ":"))
    with open(os.path.join(root, "missing.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(missing))
    used = {code for entry in catalog.values() for code in entry["printings"]}
    with open(os.path.join(root, "sets.json"), "w", encoding="utf-8") as f:
        json.dump({code: sets[code] for code in sorted(used, key=lambda c: (sets.get(c, {}).get("released", ""), c)) if code in sets}, f, ensure_ascii=False, indent=0)
    print(f"catalog: {len(catalog)} cards in {len(used)} sets; {len(missing)} not found (missing.txt)", flush=True)
    if args.offline:
        return

    # Symbols: "{W}", "{2/U}", "{T}", ...
    symbols = json.loads(fetch(f"{API}/symbology", api))["data"]
    symbol_files = {}
    for s in symbols:
        if not s.get("svg_uri"):
            continue
        file = "symbols/" + re.sub(r"[^A-Za-z0-9]+", "_", s["symbol"].strip("{}")) + ".svg"
        symbol_files[s["symbol"]] = file
        path = os.path.join(root, file)
        if not os.path.exists(path):
            save(path, fetch(s["svg_uri"], api))
    with open(os.path.join(root, "symbols.json"), "w", encoding="utf-8") as f:
        json.dump(symbol_files, f, indent=1)
    print(f"{len(symbol_files)} symbols", flush=True)

    if args.no_images:
        return
    seen = set()
    todo = [(url, path) for url, path in downloads + later if not (path in seen or seen.add(path)) and not os.path.exists(path)]
    print(f"{len(seen)} images, {len(todo)} to download", flush=True)
    images = RateLimiter(args.rate)
    done, failed, started = 0, [], time.monotonic()

    low_disk = threading.Event()

    def get(item):
        url, path = item
        if low_disk.is_set():
            return
        if shutil.disk_usage(root).free < args.min_free_gb * 1e9:
            low_disk.set()
            return
        save(path, fetch(url, images))

    with concurrent.futures.ThreadPoolExecutor(args.workers) as pool:
        futures = {pool.submit(get, item): item for item in todo}
        for future in concurrent.futures.as_completed(futures):
            done += 1
            if future.exception() is not None:
                failed.append(f"{futures[future][0]}\t{future.exception()}")
            if done % 500 == 0 or done == len(todo):
                rate = done / max(time.monotonic() - started, 1e-9)
                print(f"  {done}/{len(todo)} ({rate:.1f}/s, {len(failed)} failed, ~{(len(todo) - done) / max(rate, 1e-9) / 60:.0f} min left)", flush=True)
    with open(os.path.join(root, "failed.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(failed))
    if low_disk.is_set():
        print(f"stopped: the disk has less than {args.min_free_gb} GB free; rerun to resume once there's room", flush=True)
    print(f"done: {len(todo) - len(failed)} downloaded or skipped, {len(failed)} failed (failed.txt)", flush=True)


if __name__ == "__main__":
    sys.exit(main())

using System.Text;
using System.Text.Json;
using MTGDuel.Server.Decks;

namespace MTGDuel.Server.Cards;

/// <summary>One printing of a card: its set and collector number (the reference decks keep), Scryfall id and flags.</summary>
public sealed record CardPrinting(string Set, string Number, string Id, IReadOnlyList<string> Flags)
{
    /// <summary>"m10:146": how a deck names the printing whose art it shows.</summary>
    public string Ref => $"{Set}:{Number}";
}

/// <summary>
/// Every printing of every card, from the art catalog's "versions" (tools/sync_card_art.py), so a deck can show the art
/// of the set it was built from: listed for the deck builder, found from a decklist's "(M10) 146", and served as image
/// files by reference. A printing whose image isn't on disk (the sync hasn't reached it) is served as the card's
/// default art instead. Reloaded when the catalog file changes.
/// </summary>
public sealed class Printings(string assetsRoot)
{
    sealed record Card(string Name, IReadOnlyList<CardPrinting> Versions, IReadOnlyList<(string Art, string Scan)> DefaultFaces);

    readonly Lock _lock = new();
    Dictionary<string, Card> _byName = new();
    Dictionary<string, (CardPrinting Printing, Card Card)> _byRef = new();
    Dictionary<string, string> _compact;
    DateTime _loaded;

    string CatalogPath => Path.Combine(assetsRoot, "catalog.json");

    /// <summary>A card's printings, oldest first (within a set, the plain one first); empty when there are none.</summary>
    public IReadOnlyList<CardPrinting> Of(string name) => Current().ByName.TryGetValue(DeckCatalog.Normalize(name ?? ""), out var card) ? card.Versions : [];

    /// <summary>
    /// The printing of a card a decklist names: by set and collector number, or by set alone (its first printing
    /// there); null when the card has none such.
    /// </summary>
    public string Find(string name, string set, string number)
    {
        if (string.IsNullOrEmpty(set))
            return null;
        var versions = Of(name);
        var found = number is null
            ? versions.FirstOrDefault(x => x.Set == set)
            : versions.FirstOrDefault(x => x.Set == set && string.Equals(x.Number, number, StringComparison.OrdinalIgnoreCase));
        return found?.Ref;
    }

    /// <summary>The reference itself when it names one of the card's printings, else null (an old or mistyped one).</summary>
    public string Check(string name, string printing)
    {
        if (string.IsNullOrEmpty(printing) || printing.Split(':') is not [var set, var number])
            return null;
        return Find(name, set, number);
    }

    /// <summary>
    /// Per card, its printings as one compact string: "lea:161 leb:162 … 2xm:117|borderless", oldest first. What the
    /// deck builder downloads once, beside the pool.
    /// </summary>
    public IReadOnlyDictionary<string, string> Compact(IEnumerable<string> names)
    {
        var (byName, _) = Current();
        lock (_lock)
        {
            if (_compact is not null)
                return _compact;
        }
        var compact = new Dictionary<string, string>();
        var text = new StringBuilder();
        foreach (var name in names)
        {
            if (!byName.TryGetValue(DeckCatalog.Normalize(name), out var card) || card.Versions.Count == 0)
                continue;
            text.Clear();
            foreach (var v in card.Versions)
            {
                if (text.Length > 0)
                    text.Append(' ');
                text.Append(v.Ref);
                if (v.Flags.Count > 0)
                    text.Append('|').Append(string.Join(',', v.Flags));
            }
            compact[name] = text.ToString();
        }
        lock (_lock)
            return _compact ??= compact;
    }

    /// <summary>
    /// The image file for a printing: "art" (the crop) or "scan" (the whole card), of face 0 or a later one. When the
    /// printing's file isn't downloaded, the card's default art; null when there's nothing to show.
    /// </summary>
    public string FileFor(string printing, string kind, int face)
    {
        if (kind is not ("art" or "scan") || !Current().ByRef.TryGetValue(printing ?? "", out var found))
            return null;
        var folder = kind == "art" ? "art" : "scans";
        var id = found.Printing.Id;
        foreach (var suffix in face == 0 ? [""] : new[] { face == 1 ? "-b" : $"-{face}", "" })
        {
            var path = Path.Combine(assetsRoot, folder, id + suffix + ".jpg");
            if (File.Exists(path))
                return path;
        }
        var faces = found.Card.DefaultFaces;
        if (faces.Count == 0)
            return null;
        var own = faces[Math.Min(face, faces.Count - 1)];
        // Faces sharing one image have no paths of their own: the front's.
        var relative = kind == "art" ? own.Art ?? faces[0].Art : own.Scan ?? faces[0].Scan;
        return relative is null ? null : Path.Combine(assetsRoot, relative);
    }

    (Dictionary<string, Card> ByName, Dictionary<string, (CardPrinting Printing, Card Card)> ByRef) Current()
    {
        lock (_lock)
        {
            if (!File.Exists(CatalogPath))
                return (_byName, _byRef);
            var written = File.GetLastWriteTimeUtc(CatalogPath);
            if (written == _loaded)
                return (_byName, _byRef);
            var byName = new Dictionary<string, Card>();
            var byRef = new Dictionary<string, (CardPrinting Printing, Card Card)>();
            using (var stream = File.OpenRead(CatalogPath))
            using (var document = JsonDocument.Parse(stream))
            {
                foreach (var entry in document.RootElement.EnumerateObject())
                {
                    var value = entry.Value;
                    var versions = new List<CardPrinting>();
                    if (value.TryGetProperty("versions", out var list))
                        foreach (var v in list.EnumerateArray())
                            versions.Add(new CardPrinting(v.GetProperty("set").GetString(), v.GetProperty("number").GetString(), v.GetProperty("id").GetString(),
                                v.TryGetProperty("flags", out var flags) ? flags.EnumerateArray().Select(x => x.GetString()).ToList() : []));
                    var faces = value.GetProperty("faces").EnumerateArray()
                        .Select(x => (Art: x.TryGetProperty("art", out var a) ? a.GetString() : null, Scan: x.TryGetProperty("scan", out var s) ? s.GetString() : null))
                        .ToList();
                    var card = new Card(entry.Name, versions, faces);
                    byName.TryAdd(DeckCatalog.Normalize(entry.Name), card);
                    foreach (var face in value.GetProperty("faces").EnumerateArray())
                        if (face.GetProperty("name").GetString() is { } faceName)
                            byName.TryAdd(DeckCatalog.Normalize(faceName), card);
                    foreach (var v in versions)
                        byRef.TryAdd(v.Ref, (v, card));
                }
            }
            (_byName, _byRef, _compact, _loaded) = (byName, byRef, null, written);
            return (_byName, _byRef);
        }
    }
}

using System.Text.RegularExpressions;

namespace MTGEngine.Core;

/// <summary>
/// Words for the triggers of a card that CardDefinition.NoteTriggerTexts couldn't name from its lines (a "• Khans — At the
/// beginning of …", a station's "8+ | Whenever …", a "To solve — …", a "When …" with a comma inside it, one the lowering put
/// into other nodes), so a player ordering them is told what each is, not its number on the card.
/// </summary>
static class TriggerNames
{
    const RegexOptions Any = RegexOptions.IgnoreCase;

    public static void NameTheRest(IReadOnlyList<LineRules> lines, IReadOnlyList<Ability> abilities, string card)
    {
        // The card as it names itself, not as the lowered text has it ("when shessra enters", "whenever {this} attacks").
        var face = card?.Split(" // ")[0] ?? "";
        var called = face.Split(',')[0];
        string Named(string text) => called.Length == 0 || text is null ? text
            : Regex.Replace(text, $@"\{{this\}}|(?<!\bthis )\b{Regex.Escape(called)}(?!\w)|(?<!\bthis )\b{Regex.Escape(called.Split(' ')[0])}(?= (?:enters|attacks|dies|deals|leaves|blocks|becomes|enter|attack|deal)\b)", m => m.Value.Contains(' ') || m.Value[0] == '{' ? called : called.Split(' ')[0], Any);

        var triggers = abilities.Select(Inner).OfType<TriggeredAbility>().Where(x => x.Effect is not null).ToList();
        var unnamed = triggers.Where(x => !Interpreter.TriggerText.TryGetValue(x.Effect, out _)).ToList();
        if (triggers.Count < 2 || unnamed.Count == 0)
            return;
        var taken = triggers.Except(unnamed).Select(x => Interpreter.TriggerText.TryGetValue(x.Effect, out var text) ? Named(text) : null).ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<(Event Trigger, string Text)> said = [];
        List<string> reminders = [];
        foreach (var line in lines.Where(x => !string.IsNullOrWhiteSpace(x.Text)))
        {
            // (Not what a reminder says, nor a quoted ability the card gives something.)
            var text = Regex.Replace(Regex.Replace(line.Text, @"\([^)]*\)", " "), "[\"“][^\"”]*[\"”]", " ").Trim();
            var sentences = Regex.Matches(text, @"(?:^|(?<=[.!—|•]\s*))(?:(?:when|whenever|at)\b(?!\s+(?:you|they|that player) do\b)|to solve —)[^.]*", Any).Select(x => x.Value.Trim()).ToList();
            // (A mode chosen as the permanent entered holds its trigger as a delayed one: "• Khans — At the beginning of …".)
            var read = line.Abilities.Select(Inner).Select(x => x switch
                {
                    TriggeredAbility { Effect: not null, Trigger: var on } => on,
                    Mode { Effect: Delayed { When: var on } } => on,
                    _ => null,
                }).Where(x => x is not null).ToList();
            // (Or it's further in: "Disappear — At the beginning of …", "To solve — …", a station's "8+ | Whenever …".)
            if (read.Count == 0)
                read = line.Abilities.SelectMany(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x, into => into is not GrantAbility)).OfType<TriggeredAbility>().Where(x => x.Effect is not null).Select(x => x.Trigger).ToList();
            // (One ability, of which later sentences are part: "… When you do, …", "… When one or more cards are milled this way, …".)
            if (sentences.Count >= read.Count && (sentences.Count == read.Count || read.Count == 1))
                said.AddRange(read.Select((x, i) => (x, sentences[i])));
            // One sentence with several triggers ("Whenever you cast your first instant spell, first sorcery spell, or …").
            else if (sentences.Count == 1)
                said.AddRange(read.Select(x => (x, sentences[0])));
            // "Partner with Haldan, Avid Arcanist": a keyword the lowering read as its trigger.
            else if (sentences.Count == 0 && read.Count == 1 && text.Length < 60)
                said.Add((read[0], text));
            // "Partner with Regna, the Redeemer (When this creature enters, …)": the keyword.
            else if (sentences.Count == 0 && Regex.IsMatch(line.Text, @"\((?:when|whenever|at) ", Any) && text.Length is > 0 and < 60)
                reminders.Add(text);
        }
        foreach (var trigger in unnamed.ToList())
        {
            // The rewritten ability's trigger is still the line's.
            var at = said.FindIndex(x => ReferenceEquals(x.Trigger, trigger.Trigger));
            if (at < 0)
                at = said.FindIndex(x => Equals(x.Trigger, trigger.Trigger));
            if (at < 0)
                continue;
            Name(trigger, said[at].Text);
            said.RemoveAt(at);
            unnamed.Remove(trigger);
        }
        var left = said.Where(x => !taken.Contains(Short(Named(x.Text)))).Select(x => x.Text).ToList();
        if (left.Count == unnamed.Count)
            for (var i = 0; i < unnamed.Count; i++)
                Name(unnamed[i], left[i]);
        else if (unnamed.Count == 1 && reminders.Where(x => !taken.Contains(Capital(x))).ToList() is [var keyword])
            Name(unnamed[0], keyword);

        // By the trigger alone ("When this creature enters"), or the whole sentence where another is named so.
        void Name(TriggeredAbility trigger, string sentence)
        {
            var name = Short(Named(sentence));
            if (!taken.Add(name) || said.Count(x => string.Equals(Short(Named(x.Text)), name, StringComparison.OrdinalIgnoreCase)) > 1)
                taken.Add(name = Capital(Named(sentence.Length > 90 ? sentence[..87].TrimEnd() + "…" : sentence)));
            Interpreter.TriggerText.AddOrUpdate(trigger.Effect, name);
        }
    }

    /// <summary>What a trigger with no printed words does, in words ("Draw a card"), or null where that can't be said.</summary>
    public static string Does(TriggeredAbility trigger) =>
        KeywordAbilities.StandsFor(trigger) is { } keyword ? Spaced(keyword)
        : trigger.Effect is { } effect && Interpreter.Describe(effect) is { Length: > 0 } words
            // (Not where a step of it is only a node's name: "Optional, conditional".)
            && words.Split(", ").All(x => x.Contains(' ') || x.ToLowerInvariant() is "tap" or "untap" or "destroy" or "exile" or "sacrifice") ? words
        : null;

    static Ability Inner(Ability ability) => ability is LabeledAbility { Ability: var inner } ? inner : ability;

    static string Short(string sentence) => Capital(Regex.Match(sentence, @"^[^,]*").Value.Trim());

    static string Capital(string text)
    {
        text = Interpreter.Recased(text);
        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }

    static string Spaced(string keyword) => Regex.Replace(keyword, "(?<=[a-z])(?=[A-Z])", " ");
}

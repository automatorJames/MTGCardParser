namespace MTGEngine.Core;

/// <summary>
/// One copy effect on a permanent (707.2, layer 1): the copiable values it gives and how long it lasts. With no end it
/// is for good; <see cref="UntilTurn"/> ends it as that turn ends ("until end of turn", "until your next turn");
/// <see cref="SourceZoneChanges"/> as its <see cref="Source"/> leaves the battlefield ("until this aura leaves the
/// battlefield"); <see cref="While"/> when its condition stops holding ("for as long as this equipment remains attached
/// to it"), judged from <see cref="SourceController"/>'s side with "it" the copy. The permanent is the latest lasting
/// layer's copy, or its own card when none is left (<see cref="GameObject.CopyLayers"/>).
/// </summary>
public sealed record CopyLayer(CardDefinition Copy, int? UntilTurn = null, Condition While = null, ObjectId? Source = null, PlayerId? SourceController = null, int SourceZoneChanges = -1, bool UntilFaceDown = false)
{
    // UntilFaceDown: "until this creature is turned face down" (Vesuvan Shapeshifter), ended as the copier is face down (Game.CopyHolds).

    /// <summary>Whether the copy effect ends at all.</summary>
    public bool Ends => UntilTurn is not null || While is not null || SourceZoneChanges >= 0 || UntilFaceDown;

    /// <summary>The object with the copy effects <paramref name="ending"/> picks gone: the latest left decides what it is, or nothing does and it's itself again.</summary>
    public static GameObject Without(GameObject obj, Func<CopyLayer, bool> ending)
    {
        var remaining = (obj.CopyLayers ?? []).RemoveAll(x => ending(x));
        return remaining.Count > 0
            ? obj with { Card = remaining[^1].Copy, CopyLayers = remaining, CopyUntilTurn = remaining[^1].UntilTurn }
            : obj with { Card = obj.OriginalCard ?? obj.Card, OriginalCard = null, CopyLayers = null, CopyUntilTurn = null };
    }
}

public sealed partial class Game
{
    /// <summary>
    /// Ends the copy effects that lasted "until this leaves the battlefield" or "for as long as …" and no longer do: the
    /// source left (or left and came back, a new object), or the condition is false. True when one ended.
    /// </summary>
    bool EndLapsedCopies()
    {
        var ended = false;
        foreach (var obj in State.Battlefield.Where(x => x.CopyLayers is { Count: > 0 }).ToList())
            foreach (var layer in obj.CopyLayers.Where(x => !CopyHolds(x, obj.Id)).ToList())
            {
                Emit(new CopyEnded(obj.Id, layer));
                ended = true;
            }
        return ended;
    }

    /// <summary>Whether a copy effect still lasts: its source where it was and its condition true, "it" being the copy.</summary>
    public bool CopyHolds(CopyLayer layer, ObjectId copier)
    {
        if (layer.UntilFaceDown && State.Object(copier) is { FaceDown: true })
            return false;
        if (layer.SourceZoneChanges >= 0 && (layer.Source is not { } source || State.Object(source) is not { Zone: Zone.Battlefield } holder || holder.ZoneChangeCount != layer.SourceZoneChanges))
            return false;
        if (layer.While is not { } condition)
            return true;
        var ctx = new EffectContext(this, layer.SourceController ?? State.Object(copier)?.Controller ?? State.ActivePlayer, layer.Source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance),
            TriggerSubject: TargetRef.Of(copier), Last: [TargetRef.Of(copier)]);
        return Conditions.Evaluate(condition, ctx) == true;
    }

    /// <summary>
    /// What a copy effect's exceptions make of the copy (707.9b): "except its name is {this}", "it doesn't copy that
    /// creature's color", "it's legendary and snow in addition to its other types", "it's 7/7", "it has flying and this
    /// ability", "those creatures aren't legendary" are part of the copy's copiable values, so they last exactly as long as
    /// the copy does and a copy of the copy has them too. What isn't a value of the copy ("it enters with two additional
    /// +1/+1 counters on it") is left to be done, in order. "If it's a creature, …" is judged on the copy. The
    /// <paramref name="copier"/> is what becomes the copy (null for a token made as one).
    /// </summary>
    public static (CardDefinition Copy, List<Effect> Others) WithExceptions(CardDefinition copied, GameObject copier, IEnumerable<Effect> exceptions)
    {
        var card = copied;
        List<Effect> rest = [];
        foreach (var exception in exceptions ?? [])
            Take(exception);
        return (card, rest);

        void Take(Effect exception)
        {
            switch (exception)
            {
                case Sequence sequence:
                    foreach (var step in sequence.Steps)
                        Take(step);
                    return;
                // "Except it has vanishing 3 if that creature doesn't have vanishing" (Flesh Duplicate).
                case Conditional { If: HasKeywordsCondition { Negated: true, Keywords: var had }, Then: { } then, Else: null }:
                    if (!copied.Abilities.OfType<KeywordLine>().Any(x => x.Keywords.Any(k => had.Contains(k.Keyword))))
                        Take(then);
                    return;
                // "Except its name is {this}": the name of what became the copy.
                // "Except it's a legendary alien named Prisoner Zero".
                case KeepsName { Name: { } named }:
                    card = card with { Name = named };
                    return;
                case KeepsName when copier is not null:
                    card = card with { Name = (copier.OriginalCard ?? copier.Card).Name };
                    return;
                // "Except it doesn't copy that creature's color": the color it has under this copy effect.
                case KeepsColor when copier is not null:
                    card = card with { Colors = copier.Card.Colors };
                    return;
                // "If it's a creature, it enters with two additional +1/+1 counters on it and has changeling": of the copy.
                case Conditional { If: IsKind { Qualified: null, Kinds.Count: > 0 } kind, Then: { } then, Else: var otherwise } when It(kind.Object) && kind.Kinds.All(x => x.Vocabulary == "CardType"):
                    if (kind.Kinds.Any(x => card.Types.Contains(CardDefinition.Normalize(x.Value))) != kind.Negated)
                        Take(then);
                    else if (otherwise is not null)
                        Take(otherwise);
                    return;
                // "Except it's a 4/4 spider human hero in addition to its other types", "it's 7/7", "it's white".
                case Animate { Duration: null, Transforms: false, Still: null } animate when It(animate.Objects) && IsFixed(animate.Power) && IsFixed(animate.Toughness)
                    && IsFixed(animate.BaseStats?.Power) && IsFixed(animate.BaseStats?.Toughness) && Foldable(animate.Keywords):
                {
                    if (TypeChange.OfAnimate(animate) is { } change)
                        card = Changed(card, change);
                    if ((animate.BaseStats ?? (animate.Power is not null || animate.Toughness is not null ? new StatsMod(animate.Power, animate.Toughness) : null)) is { } stats)
                        card = WithStats(card, stats);
                    if (animate.Keywords is { Count: > 0 } keywords)
                        card = WithKeywords(card, keywords);
                    if (animate.AllCreatureTypes)
                        card = WithKeywords(card, [new KeywordInstance("Changeling")]);
                    return;
                }
                // "Except its starting loyalty is 1" (Jace, Mirror Mage).
                case SetStats { Which: "Loyalty", Amount: Fixed { Value: var loyalty } } starting when It(starting.Objects):
                    card = card with { Loyalty = loyalty };
                    return;
                // "Except its power and toughness are equal to this creature's power and toughness" (Hulking Metamorph): what became the
                // copy, as it was cast.
                case SetStats { Which: "PowerAndToughness", Amount: CharacteristicOf { Of: Self } } own when copier is not null && It(own.Objects):
                {
                    var size = CopiableCard(copier);
                    card = WithStats(card, new StatsMod(new Fixed(size.Power ?? 0), new Fixed(size.Toughness ?? 0)));
                    return;
                }
                // "Except the token has no mana cost" (Vizier of Many Faces).
                case BecomesAspect { Duration: null, Aspects: [{ Value: "NoManaCost", Vocabulary: "CardAspect" }] } aspect when It(aspect.Objects):
                    card = card with { ManaCost = ManaCost.Free, NoManaCost = true };
                    return;
                // "Except it's legendary and snow in addition to its other types", "except those creatures aren't legendary".
                case BecomesAspect { Duration: null } aspect when It(aspect.Objects)
                    && (aspect.Negated ? TypeChange.Removable(aspect.Aspects) : aspect.Aspects.All(x => x.Vocabulary is "CardType" or "Supertype" or "ManaColor" || TypeChange.SubtypeVocabularies.Contains(x.Vocabulary)))
                    && (aspect.Negated ? TypeChange.Removal(aspect.Aspects) : TypeChange.OfAspects(aspect.Aspects, aspect.InAddition, null)?.With(aspect.OnlyTheseColors)) is { } aspectChange:
                    card = Changed(card, aspectChange);
                    return;
                // "Except it has flying", "except he has hexproof".
                case Pump { Duration: null, Power: null, Toughness: null, BaseStats: null, Remove: false, PerEach: null, ChoiceOf: null, Keywords.Count: > 0 } pump when It(pump.Objects) && Foldable(pump.Keywords):
                    card = WithKeywords(card, pump.Keywords);
                    return;
                // "Except it has '{u}{b}, {t}: destroy target creature with the same name as this creature'", "it has this ability".
                case GrantAbility { Ability: not SameAbility } grant when It(grant.Objects) && Foldable(grant.Alongside):
                    card = grant.Ability is KeywordLine line ? WithKeywords(card, line.Keywords) : card with { Abilities = card.Abilities.Add(grant.Ability) };
                    if (grant.Limits is not null)
                        card = card with { Abilities = card.Abilities.Add(grant.Limits) };
                    if (grant.Alongside is { Count: > 0 } alongside)
                        card = WithKeywords(card, alongside);
                    return;
                default:
                    rest.Add(exception);
                    return;
            }
        }
    }

    /// <summary>
    /// What an object is as it has become what its own "as this creature enters, it becomes your choice of …", "this creature enters as a 5/2
    /// creature with haste" gives: <paramref name="shape"/>, which <paramref name="said"/> says; null where that isn't from there. Only an ability that
    /// sets power and toughness gives what is copied (707.2).
    /// </summary>
    internal static CardDefinition ShapedAsItEnters(GameObject obj, Effect said, Animate shape) =>
        shape.Duration is null && obj.Zone == Zone.Battlefield
            && obj.Card.Abilities.Any(x => x is ReplacementAbility { Effect: AsEventHappens or EntersBattlefield { Objects: null or Self } } own && MTGRulesIR.Lowering.NodeWalker.Nodes(own).ToList() is var nodes
                && nodes.Any(node => ReferenceEquals(node, said)) && nodes.Any(node => node is Animate or Pump { BaseStats: not null }))
            && WithExceptions(CopiableCard(obj), obj, [shape]) is { Others.Count: 0, Copy: var copy } ? copy : null;

    /// <summary>The copy itself, as an exception names it: "it", "he", "those creatures", or unnamed.</summary>
    static bool It(Selector selector) => selector is null or Self or Reference { Binding: null };

    static bool IsFixed(Quantity quantity) => quantity is null or Fixed;

    /// <summary>Keywords a copy can have as printed: no amount still to count, nothing still to choose.</summary>
    static bool Foldable(IReadOnlyList<KeywordInstance> keywords) => keywords is null || keywords.All(k => IsFixed(k.Amount) && k.Parameter is null);

    static CardDefinition WithKeywords(CardDefinition card, IReadOnlyList<KeywordInstance> keywords) =>
        card with
        {
            Abilities = card.Abilities.AddRange(KeywordAbilities.Expand([new KeywordLine(keywords)], false)),
            Keywords = card.Keywords.Union(keywords.SelectMany(KeywordAbilities.NamesOf)),
        };

    static CardDefinition WithStats(CardDefinition card, StatsMod stats)
    {
        // 707.9d: an exception that sets power or toughness means the copy doesn't have the characteristic-defining ability
        // that would define it ("its power and toughness are each equal to the number of swamps you control"): a Quicksilver
        // Gargantuan copying Nightmare is a 7/7, not a 0/0.
        bool Defines(string which) => which switch
        {
            "Power" => stats.Power is Fixed,
            "Toughness" => stats.Toughness is Fixed,
            _ => stats.Power is Fixed || stats.Toughness is Fixed,
        };
        bool DefinesIt(Effect effect) => effect is SetStats { Objects: null or Self } set && Defines(set.Which);
        // (Tarmogoyf's says power and toughness apart, Aven Trailblazer's stands under an ability word.)
        Ability Without(Ability ability) => CardDefinition.Unwrap(ability) is StaticAbility { Effect: var effect } own
            ? DefinesIt(effect) ? null
                : effect is Sequence { Steps: var steps } && steps.Any(DefinesIt) ? steps.Where(x => !DefinesIt(x)).ToList() is { Count: > 0 } left ? own with { Effect = left.Count == 1 ? left[0] : new Sequence(left) } : null
                : ability
            : ability;
        if (card.Abilities.Any(x => Without(x) != x))
            card = card with { Abilities = card.Abilities.Select(Without).Where(x => x is not null).ToImmutableList() };
        if (stats.Power is Fixed { Value: var power })
            card = card with { Power = power, PrintedPower = power.ToString() };
        if (stats.Toughness is Fixed { Value: var toughness })
            card = card with { Toughness = toughness, PrintedToughness = toughness.ToString() };
        return card;
    }

    /// <summary>A card's types, subtypes, supertypes and colors as a type change leaves them (as Characteristics applies one).</summary>
    static CardDefinition Changed(CardDefinition card, TypeChange change)
    {
        var types = card.Types;
        var subtypes = card.Subtypes;
        var supertypes = card.Supertypes;
        var colors = card.Colors;
        var keywords = card.Keywords;
        if (change.Types is { Count: > 0 })
            types = change.InAddition || change.Retains ? types.Union(change.Types) : change.Types.ToImmutableHashSet();
        // "It's a Vehicle artifact ... and it loses all other card types": keep only subtypes of the
        // remaining type, including any the original already had, then add the stated subtype.
        if (!change.InAddition && change.Types is ["Artifact" or "Enchantment"])
        {
            var allowed = types.Contains("Artifact") ? TypeChange.ArtifactSubtypes : TypeChange.EnchantmentSubtypes;
            subtypes = subtypes.Intersect(allowed).Union(change.Subtypes ?? []);
        }
        else if (change.Subtypes is { Count: > 0 })
            subtypes = change.InAddition || change.Retains ? subtypes.Union(change.Subtypes) : change.Subtypes.ToImmutableHashSet();
        if (change.Colors is { } newColors)
            colors = change.InAddition && !change.OnlyTheseColors ? colors.Union(newColors) : newColors.ToImmutableHashSet();
        if (change.Supertypes is { Count: > 0 } gained)
            supertypes = supertypes.Union(gained);
        if (change.Removes is { Count: > 0 } removed)
            types = types.Except(removed);
        if (change.RemovesSubtypes is { Count: > 0 } removedSubtypes)
            subtypes = subtypes.Except(removedSubtypes);
        if (change.RemovesSupertypes is { Count: > 0 } removedSupertypes)
            supertypes = supertypes.Except(removedSupertypes);
        if (change.RemovesCreatureTypes)
        {
            subtypes = subtypes.Where(x => Characteristics.IsLandType(x) || TypeChange.OtherSubtypes.Contains(x)).ToImmutableHashSet();
            keywords = keywords.Remove("Changeling");
        }
        return card with { Types = types, Subtypes = subtypes, Supertypes = supertypes, Colors = colors, Keywords = keywords };
    }
}

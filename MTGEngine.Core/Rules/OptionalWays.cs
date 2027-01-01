namespace MTGEngine.Core;

/// <summary>
/// What an optional cost of a spell (kicker, teamwork, bargain, a promised gift, "you may blight 1", collected evidence) changes about how it can be
/// cast: which targets it asks for (601.2b-c: the cost is announced before the targets), and what it costs.
/// </summary>
public sealed partial class Game
{
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, TargetSlot[]> _plainSlots = new();

    /// <summary>The targets of a spell cast with none of its optional costs paid: "if this spell was kicked, return another target …" asks for none.</summary>
    static TargetSlot[] PlainSlots(CardDefinition card) => _plainSlots.GetValue(card, x => SlotsWith(x, []).ToArray());

    /// <summary>The targets a spell asks for when it's cast with <paramref name="options"/>. (A modal spell's are checked as its modes are chosen.)</summary>
    static List<TargetSlot> SlotsWith(CardDefinition card, ICollection<string> options) =>
        [.. TargetSlots.Of(card.SpellEffects.Where(e => e is not ModalEffect).Select(e => Specialize(e, options)).Where(e => e is not null))];

    /// <summary>Whether paying the optional cost recorded as <paramref name="how"/> changes the targets <paramref name="card"/> asks for.</summary>
    static bool TargetsHangOn(CardDefinition card, string how) =>
        !card.IsPermanentCard && card.SpellEffects.OfType<Conditional>().Any(x => x.If switch
        {
            WasCastWith cast => OptionOf(cast.How) == how,
            MTGRulesIR.Model.ChoiceMade made => made.Choice == how,
            { } other => WasBargained(other) is not null && how == "Bargained",
            _ => false,
        } && TargetSlots.Of([x.Then]).Any());

    /// <summary>"If this spell was bargained" (true) or "… wasn't bargained" (false) of the spell itself; null for any other condition.</summary>
    static bool? WasBargained(Condition condition) =>
        condition is ObjectIs { Object: Self or Reference { Text: "ThisSpell" }, Aspects: [{ Value: "Bargained" }] } bargained ? !bargained.Negated : null;

    /// <summary>The name a way of casting is recorded under ("if this spell was foretold", "if this spell's additional cost was paid").</summary>
    internal static string OptionOf(string how) => how switch { "Foretell" => "Foretold", "AdditionalCostPaid" => "AdditionalCost", _ => how };

    /// <summary>
    /// Whether an optional cost is paid, for a spell whose targets hang on it: not where it would leave a target without a candidate,
    /// and always where only it gives the spell one (Highly Illogical at a spell of mana value 3 is kicked). Else, null, the caster is asked.
    /// </summary>
    bool? PaidForTargets(CardDefinition card, PlayerId player, ObjectId id, int x, ICollection<string> options, string how) =>
        !TargetsHangOn(card, how) ? null
        : !TargetsAvailable(SlotsWith(card, [.. options, how]), player, id, x, conditionsMet: true) ? false
        : !TargetsAvailable(SlotsWith(card, options), player, id, x, conditionsMet: true) ? true
        : null;

    /// <summary>Whether <paramref name="obj"/>, without targets for its plain text, has them with an optional cost its caster can pay now.</summary>
    bool TargetsWithOption(GameObject obj, PlayerId player, int x = 0) =>
        !obj.Card.IsPermanentCard && obj.Card.SpellEffects.Any(e => e is Conditional)
        && OpenOptions(obj, player).Any(how => PaidForTargets(obj.Card, player, obj.Id, x, [], how) == true);

    /// <summary>The optional costs of <paramref name="obj"/> that <paramref name="player"/> could pay on top of its mana cost now.</summary>
    IEnumerable<string> OpenOptions(GameObject obj, PlayerId player)
    {
        var (card, mana) = (obj.Card, obj.Card.ManaCost.WithX(0));
        if (Kickers(card).Any(k => k.Cost.X == 0 && AffordsMana(PaidAs(obj, ["Kicked"]), player, mana.Plus(k.Cost)))
            || card.Abilities.OfType<KeywordLine>().SelectMany(k => k.Keywords).Any(k => CardDefinition.Normalize(k.Keyword) == "Kicker" && k.Cost is not null and not MTGRulesIR.Model.PayMana
                && AdditionalPayable(k.Cost, player, obj.Id, 0) && AffordsOnTop(k.Cost, mana, player, obj.Id)))
            yield return "Kicked";
        if (TeamworkOpen(card, player))
            yield return "Teamwork";
        if (BargainOpen(card, player))
            yield return "Bargained";
        if (card.Keywords.Contains("Gift"))
            yield return "GiftPromised";
        foreach (var optional in AdditionalCostsOf(card).OfType<ActionCost>().Select(c => c.Action).OfType<Optional>())
            if (AdditionalPayable(PaidIn(optional), player, obj.Id, 0) && AffordsOnTop(PaidIn(optional), mana, player, obj.Id))
                yield return "AdditionalCost";
    }

    static Cost PaidIn(Optional optional) => optional.Effect is PayCost pay ? pay.Cost : new ActionCost(optional.Effect);

    bool BargainOpen(CardDefinition card, PlayerId player) =>
        card.Keywords.Contains("Bargain") && State.Battlefield.Any(x => x.Controller == player && (x.Card.IsArtifact || x.Card.IsEnchantment || x.IsToken));

    /// <summary>
    /// Whether what a cost change of the spell itself asks holds: "costs {1} less to cast if it's bargained", "… if evidence was
    /// collected" of the way it is being cast, <paramref name="options"/>; null, before that is chosen, whether it could be.
    /// </summary>
    bool CostConditionHolds(Condition condition, EffectContext ctx, GameObject spell, PlayerId player, ICollection<string> options) =>
        condition switch
        {
            ObjectIs { Object: Self or Reference { Binding: null }, Aspects: [{ Value: "Bargained" }], Negated: false } => options?.Contains("Bargained") ?? BargainOpen(spell.Card, player),
            MTGRulesIR.Model.ChoiceMade { Choice: "EvidenceCollected" } => options?.Contains("EvidenceCollected")
                ?? AdditionalCostsOf(spell.Card).OfType<ActionCost>().Select(c => c.Action).OfType<Optional>()
                    .Any(x => x.Effect is KeywordAction { Actions: [{ Keyword: "CollectEvidence" }] } && AdditionalPayable(PaidIn(x), player, spell.Id, 0)),
            _ => Conditions.Evaluate(condition, ctx) == true,
        };

    /// <summary>Whether <paramref name="spell"/> can be paid for only with the option that makes it cheaper, <paramref name="how"/>, which then isn't asked about.</summary>
    bool NeededForMana(GameObject spell, PlayerId player, ManaCost mana, ICollection<string> options) =>
        !ManaPayment.CanPay(State, player, CostToCast(spell, player, mana, null, options: options), HasConvoke(spell, spell.Card, player), SpellPurpose(spell));

    /// <summary>"If this spell was kicked, it has split second" (Molten Disaster): of the way it was cast.</summary>
    static bool SplitSecondAsCast(GameObject spell) =>
        spell.Card.SpellEffects.Any(e => e is Conditional { If: WasCastWith { Twice: false } cast, Then: Pump { Keywords: { } given } }
            && given.Any(k => CardDefinition.Normalize(k.Keyword) == "SplitSecond") && spell.WasCastWith(OptionOf(cast.How)) != cast.Negated);
}

namespace MTGEngine.Core;

/// <summary>Turning a face-down permanent face up by paying its morph, megamorph or disguise cost: a special action, any time its controller has priority.</summary>
public sealed record TurnFaceUp(ObjectId Permanent) : LegalAction { public override string ToString() => $"turn {Permanent} face up"; }

public sealed partial class Game
{
    /// <summary>The alternative index that marks casting a card face down for {3}.</summary>
    const int FaceDownCast = -3;

    static readonly ImmutableHashSet<string> _faceDownKeywords = ["Morph", "Megamorph", "Disguise"];

    /// <summary>The cost to turn a card face up, if it has morph, megamorph or disguise.</summary>
    /// <summary>Whether the card can be cast face down (it has morph, megamorph or disguise).</summary>
    public static bool CanBeFaceDown(CardDefinition card) => FaceUpKeyword(card) is not null;

    static KeywordInstance FaceUpKeyword(CardDefinition card) =>
        card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).FirstOrDefault(x => _faceDownKeywords.Contains(CardDefinition.Normalize(x.Keyword)) && x.Cost is not null);

    /// <summary>Whether the card has morph, megamorph or disguise and what it costs to cast it face down is there.</summary>
    bool FaceDownPayable(GameObject obj, PlayerId player) =>
        CanBeFaceDown(obj.Card) && ManaPayment.CanPay(State, player, FaceDownCost(obj, player, free: false), purpose: new ManaPayment.Purpose(Spell: obj with { FaceDown = true }));

    /// <summary>Set while the permissions are asked about cards cast face down: "a creature spell with power 2 or less" judged by the 2/2 it would be.</summary>
    bool _permittingFaceDown;

    /// <summary>
    /// The cards with morph or disguise that <paramref name="player"/> may cast face down from elsewhere than their hand, for {3}: by a permission that allows
    /// the face-down spell (Assemble the Players whatever the card's power, Mystic Forge whatever its color, by their rulings), and not one that
    /// names another cost, one alternative cost being all.
    /// </summary>
    List<(PlayPermission Permission, GameObject Card)> PermittedFaceDown(PlayerId player)
    {
        _permittingFaceDown = true;
        try
        {
            return Permitted(player).Concat(StaticPermitted(player)).Where(x => x.Permission is { Free: false, Cost: null, ForLife: false, AsAdventure: false, Extra: not MTGRulesIR.Model.PayMana } && CanBeFaceDown(x.Card.Card)).ToList();
        }
        finally { _permittingFaceDown = false; }
    }

    IEnumerable<LegalAction> PermittedFaceDownActions(PlayerId player, bool sorcerySpeed)
    {
        if (!sorcerySpeed)
            yield break;
        foreach (var (permission, obj) in PermittedFaceDown(player).DistinctBy(x => x.Card.Id))
            if (obj with { FaceDown = true, Card = FaceDownCard(obj.Card) } is var masked && !Forbidden(player, masked) && CanAffordToCast(masked, player, permission with { Cost = ManaCost.Parse("{3}") }))
                yield return new CastSpell(obj.Id, 0, Alternative: FaceDownCast);
    }

    /// <summary>
    /// What a copy of <paramref name="original"/> copies (707.2): a face-down permanent's face-down values — a nameless 2/2 with
    /// no abilities — not the card hidden under them.
    /// </summary>
    public static CardDefinition CopiableCard(GameObject original) =>
        original.FaceDown && original.Zone is Zone.Battlefield or Zone.Stack
            ? original.Chosen(Cloaked) is not null ? CloakedCard(original.Card) : FaceDownCard(original.Card)
            // (And of one cast as a prototype the prototype, 718.3c: the tokens of Skitterbeam Battalion.)
            : original.WasCastWith("Prototyped") && original.Zone is Zone.Battlefield or Zone.Stack ? Characteristics.AsPrototype(original.Card)
            : original.Card;

    /// <summary>A face-down object's characteristics: a nameless, colorless 2/2 creature with no abilities (disguise keeps ward {2}).</summary>
    public static CardDefinition FaceDownCard(CardDefinition card)
    {
        var disguised = FaceUpKeyword(card) is { } keyword && CardDefinition.Normalize(keyword.Keyword) == "Disguise";
        ImmutableList<Ability> abilities = disguised
            ? KeywordAbilities.Expand([new KeywordLine([new KeywordInstance("Ward", Cost: new PayMana(["{2}"]))])], false).ToImmutableList()
            : [];
        return new CardDefinition("", ManaCost.Free, [], ["Creature"], [], 2, 2, null, abilities, disguised ? ["Ward"] : [], [], card.IsToken);
    }

    /// <summary>How a spell was cast face down by an effect whose rider turns it face up as it would tap, deal or be dealt damage.</summary>
    public const string Masked = "Masked";

    /// <summary>A ChangeZone state: an Aura card put onto the battlefield as a non-Aura enchantment (Interpreter, ChangeZone).</summary>
    public const string NonAura = "NonAura";

    bool _unmasking;

    /// <summary>
    /// "If the creature that spell becomes as it resolves has not been turned face up and would assign or deal damage, be dealt damage,
    /// or become tapped, instead it's turned face up and …": each such creature of <paramref name="ids"/> is turned face up first.
    /// </summary>
    void Unmask(IEnumerable<ObjectId?> ids)
    {
        if (_unmasking)
            return;
        _unmasking = true;
        try
        {
            foreach (var id in ids.OfType<ObjectId>().Distinct().ToList())
                if (State.Object(id) is { Zone: Zone.Battlefield, FaceDown: true } masked && masked.WasCastWith(Masked))
                    TurnUp(id, pay: false);
        }
        finally { _unmasking = false; }
    }

    /// <summary>Casts a creature card from <paramref name="player"/>'s hand whose mana cost <paramref name="spent"/> could pay, face down and free, if they choose one.</summary>
    public void CastFaceDownWithin(PlayerId player, ManaPool spent)
    {
        var cards = State.Player(player).Hand.Select(State.Object).Where(x => x is not null && x.Card.IsCreature && spent.Pay(x.Card.ManaCost.WithX(0)) is not null)
            .Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        if (cards.Count == 0)
            return;
        var chosen = Decide(new ChooseTargets(player, "Choose a creature card to cast face down", cards, 0, 1)).Targets?.FirstOrDefault(cards.Contains);
        if (chosen?.Object is not { } card || !Decide(new YesNo(player, "Cast it face down as a 2/2 creature spell?")).Yes)
            return;
        Cast(card, player, 0, free: true, alternative: FaceDownCast, also: Masked);
    }

    /// <summary>The choice recorded on a cloaked permanent: face down it has ward {2}.</summary>
    public const string Cloaked = "Cloaked";

    /// <summary>A cloaked object's characteristics while face down: the nameless 2/2 with ward {2}.</summary>
    public static CardDefinition CloakedCard(CardDefinition card) =>
        new("", ManaCost.Free, [], ["Creature"], [], 2, 2, null,
            KeywordAbilities.Expand([new KeywordLine([new KeywordInstance("Ward", Cost: new PayMana(["{2}"]))])], false).ToImmutableList(), ["Ward"], [], card.IsToken);

    /// <summary>Manifests <paramref name="card"/>: it enters the battlefield face down as a 2/2 creature under <paramref name="controller"/>; a creature card manifested this way can be turned face up for its mana cost.</summary>
    /// <param name="cloaked">Cloaked rather than manifested: the face-down creature has ward {2}.</param>
    public ObjectId? Manifest(ObjectId card, PlayerId controller, bool cloaked = false, bool tapped = false)
    {
        if (State.Object(card) is not { } obj || obj.Zone == Zone.Battlefield)
            return null;
        if (!EnterFaceDown(card, controller, tapped))
            return null;
        Emit(new ChoiceRecorded(card, "Manifested", "true"));
        if (cloaked)
            Emit(new ChoiceRecorded(card, Cloaked, "true"));
        return card;
    }

    /// <summary>Puts a card onto the battlefield face down, and whether it got there: "return it to the battlefield face down under your control".</summary>
    public bool EnterFaceDown(ObjectId card, PlayerId controller, bool tapped = false)
    {
        // Face down before it moves, so it enters as a nameless 2/2 and its own "when this enters" doesn't trigger.
        Emit(new TurnedFace(card, FaceDown: true));
        _enteringFaceDown = card;
        try { MoveToZone(card, Zone.Battlefield, controller, tapped); }
        finally { _enteringFaceDown = null; }
        if (State.Object(card) is not { Zone: Zone.Battlefield })
            return false;
        if (!State.Object(card).FaceDown)
            Emit(new TurnedFace(card, FaceDown: true));
        return true;
    }

    /// <summary>
    /// The printed cost to turn a face-down permanent face up, for showing to its controller: its morph, megamorph or
    /// disguise cost, or a manifested creature card's mana cost (what changes it, as "morph costs cost {2} more", left out).
    /// </summary>
    public static ManaCost PrintedFaceUpMana(GameObject obj) =>
        FaceUpKeyword(obj.Card) is { Cost: PayMana mana } ? ManaCost.Parse(string.Concat(mana.Symbols))
            : obj.Chosen("Manifested") is not null && obj.Card.IsCreature ? obj.Card.ManaCost.WithX(0) : null;

    /// <summary>The mana to turn a face-down permanent face up: its morph, megamorph or disguise cost, or a manifested creature card's mana cost.</summary>
    ManaCost FaceUpMana(GameObject obj) =>
        FaceUpKeyword(obj.Card) is { Cost: PayMana mana } keyword
            // "All morph costs cost {2} more": megamorph is a morph cost too; disguise isn't.
            ? ManaCost.Parse(string.Concat(mana.Symbols)).AdjustGeneric((CardDefinition.Normalize(keyword.Keyword) is "Morph" or "Megamorph" ? KeywordCostChange(obj.Controller, "Morph") : 0) + OwnFaceUpCostChange(obj))
            // "Morph—discard a card": no mana but what others make morph cost more.
            : FaceUpAction(obj) is { } action ? ManaIn(action).AdjustGeneric(KeywordCostChange(obj.Controller, "Morph") + OwnFaceUpCostChange(obj))
            : obj.Chosen("Manifested") is not null && obj.Card.IsCreature ? obj.Card.ManaCost.WithX(0) : null;

    /// <summary>
    /// The cost to turn a face-down permanent face up that is something done and no mana ("morph—reveal a blue card in your hand",
    /// "morph—pay 5 life"), where it can be paid; null for any other.
    /// </summary>
    Cost FaceUpAction(GameObject obj) =>
        FaceUpKeyword(obj.Card)?.Cost is { } cost and not MTGRulesIR.Model.PayMana && KeywordAbilities.CostOf(cost) is var paid && BesidesManaPayable(paid, obj.Controller, obj.Id) ? paid : null;

    /// <summary>Does what such a cost asks for, once its mana is paid.</summary>
    void PayFaceUpAction(GameObject obj, Cost cost)
    {
        var (mana, actions) = (ManaCost.Free, new List<Effect>());
        if (!PlanAdditional(cost, obj.Controller, obj.Id, 0, ref mana, actions, ImmutableHashSet.CreateBuilder<string>()))
            return;
        var ctx = new EffectContext(this, obj.Controller, obj.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        foreach (var action in actions)
        {
            var before = ctx;
            ctx = AsCost(() => Interpreter.Execute(action, before), new CostPayment(action, obj.Id, []));
        }
    }

    /// <summary>
    /// "Disguise {5}{r}. This cost is reduced by {1} for each instant and sorcery card in your graveyard": a change to its own
    /// face-up cost the card states, read from the card itself (face down it has none of its abilities).
    /// </summary>
    int OwnFaceUpCostChange(GameObject obj)
    {
        var change = 0;
        var ctx = EffectContext.Snapshot(State, obj.Controller, obj.Id);
        foreach (var modification in obj.Card.Abilities.OfType<StaticAbility>().Select(x => x.Effect).OfType<CostModification>().Where(x => x is { Action: "TurnFaceUp", Spells: SelfAbility }))
        {
            var amount = ManaCost.Parse(string.Concat(modification.Amount?.Symbols ?? [])).Generic * (modification.PerEach is { } each ? Quantities.Evaluate(each, ctx) ?? 0 : 1);
            change += modification.Change == "Less" ? -amount : amount;
        }
        return change;
    }

    /// <summary>Turns a permanent face up: for its cost when it's the special action, free when an effect does it. Megamorph adds a +1/+1 counter.</summary>
    public void TurnUp(ObjectId id, bool pay)
    {
        var obj = State.Object(id);
        if (obj is not { FaceDown: true } || CantBeTurnedFaceUp(obj))
        {
            if (obj is { FaceDown: true } && !obj.Card.IsPermanentCard)
                Emit(new Revealed([id]));
            return;
        }
        var keyword = FaceUpKeyword(obj.Card);
        var paidX = 0;
        if (pay)
        {
            var action = FaceUpAction(obj);
            if (FaceUpMana(obj) is not { } cost)
                return;
            // "Disguise {x}{3}{w}", "when this creature is turned face up, exile up to x other target creatures": x is chosen as the
            // cost is paid, and kept as a spell's is.
            if (cost.X > 0)
            {
                var most = ManaPayment.MaxX(State, obj.Controller, cost, new ManaPayment.Purpose(Activating: obj, Special: ManaPayment.TurnFaceUp));
                paidX = most > 0 ? Math.Clamp(Decide(new ChooseNumber(obj.Controller, "Choose X", 0, most, obj.Id)).Number, 0, most) : 0;
                cost = cost.WithX(paidX);
            }
            if (!Pay(obj.Controller, cost, purpose: new ManaPayment.Purpose(Activating: obj, Special: ManaPayment.TurnFaceUp)))
                return;
            if (action is not null)
                PayFaceUpAction(obj, action);
        }
        if (paidX != obj.XPaid && keyword is { Cost: PayMana { Symbols: { } symbols } } && ManaCost.Parse(string.Concat(symbols)).X > 0)
            Emit(new ChoiceRecorded(id, GameObject.PaidX, paidX.ToString()));
        Emit(new TurnedFace(id, FaceDown: false));
        if (keyword is not null && CardDefinition.Normalize(keyword.Keyword) == "Megamorph")
            Emit(new CountersChanged(id, "+1/+1", 1));
        // "As this creature is turned face up, put five +1/+1 counters on it."
        foreach (var replacement in obj.Card.Abilities.OfType<ReplacementAbility>())
            if (replacement.Effect is AsEventHappens { When: ObjectEvent { Subject: null or Self, Events: ["IsTurnedFaceUp" or "EntersOrIsTurnedFaceUp"] }, Effect: { } asTurned })
                Interpreter.Execute(asTurned, new EffectContext(this, obj.Controller, id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
    }

    /// <summary>The face-down permanents <paramref name="player"/> could turn face up now.</summary>
    IEnumerable<LegalAction> FaceUpActions(PlayerId player) =>
        State.Battlefield
            .Where(x => x.Controller == player && x.FaceDown && !CantBeTurnedFaceUp(x) && FaceUpMana(x) is { } cost && ManaPayment.CanPay(State, player, cost, purpose: new ManaPayment.Purpose(Activating: x, Special: ManaPayment.TurnFaceUp)))
            .Select(x => new TurnFaceUp(x.Id));
}

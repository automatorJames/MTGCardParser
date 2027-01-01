namespace MTGEngine.Core;

/// <summary>
/// Casting keywords that work from the graveyard: escape casts the card for its escape cost (often mana and
/// exiling other cards from the graveyard), and retrace casts it for its mana cost and discarding a land card;
/// unlike flashback, the card goes where it would after resolving, so it may be cast again. Jump-start casts it for
/// its mana cost and discarding a card, and exiles it as it leaves the stack. Sneak casts a card from the hand during
/// the declare blockers step for its sneak cost and returning an unblocked attacker; surge and spectacle are costs
/// from the hand once you've cast another spell, or an opponent has lost life, this turn.
/// </summary>
public sealed partial class Game
{
    /// <summary>The alternative index that marks casting for an escape cost.</summary>
    const int EscapeCast = -16;

    /// <summary>The alternative index that marks casting with retrace.</summary>
    const int RetraceCast = -17;

    /// <summary>The alternative index that marks casting for a sneak cost.</summary>
    const int SneakCast = -18;

    /// <summary>The alternative index that marks casting with jump-start.</summary>
    const int JumpStartCast = -19;

    const int SurgeCast = -20;
    const int SpectacleCast = -21;
    const int BlitzCast = -22;
    const int PrototypeCast = -23;
    const int MiracleCast = -24;

    /// <summary>The alternative index that marks casting a card from the graveyard transformed for its disturb cost.</summary>
    public const int DisturbCast = -25;

    /// <summary>The alternative index that marks casting a card from the hand converted (its back face up) for its more-than-meets-the-eye cost.</summary>
    public const int ConvertedCast = -39;

    /// <summary>The alternative index that marks casting a card from the graveyard for its mayhem cost, the turn it was discarded.</summary>
    public const int MayhemCast = -29;

    /// <summary>The alternative index that marks casting a card from the graveyard for its harmonize cost (a creature may be tapped to reduce it by its power); the card is exiled as it leaves the stack.</summary>
    public const int HarmonizeCast = -32;

    /// <summary>Keyword costs paid instead of the mana cost that aren't offered from the hand at the usual times (see <see cref="KeywordCast"/>).</summary>
    static readonly (string Keyword, int Index, string Option)[] _otherZoneCasts = [("Escape", EscapeCast, "Escaped"), ("Sneak", SneakCast, "Sneak"), ("Miracle", MiracleCast, "Miracle"), ("Mayhem", MayhemCast, "Mayhem"), ("Harmonize", HarmonizeCast, "Harmonized")];

    /// <summary>Miracle: the first card a player draws in a turn, if it has miracle, may be cast right away for its miracle cost.</summary>
    /// <summary>
    /// "Reveal the first card you draw each turn": each permanent with that rule over the drawing player reveals the card
    /// as it's drawn, the first of the turn (or of the player's own turn), for its "whenever you reveal … this way".
    /// </summary>
    void RevealFirstDraw(ObjectId card, PlayerId player)
    {
        var first = State.ThisTurnEventList.OfType<Drew>().Count(x => x.Player == player && x.Card is not null) == 1;
        foreach (var (effect, source) in Characteristics.ActiveStatics(State))
            // "You may reveal the first card you draw each turn as you draw it": the drawing player's choice.
            if ((effect as RevealFirstDraw ?? (effect as Optional)?.Effect as RevealFirstDraw) is { } reveal && (first || reveal.EachDraw) && (!reveal.YourTurnsOnly || State.ActivePlayer == player)
                && Resolver.Players(State, reveal.Player ?? new PlayerSelector(PlayerKind.You), source.Controller, source.Id).Contains(player)
                && (effect is not Optional || Decide(new YesNo(player, $"Reveal {State.Object(card)?.Card.Name} for {source.Card.Name}?")).Yes))
                Emit(new Revealed([card], By: source.Id));
    }

    void Miracle(ObjectId card, PlayerId player)
    {
        if (State.Object(card) is not { Zone: Zone.Hand } obj || KeywordCost(WithGranted(obj), "Miracle") is not { } cost)
            return;
        if (State.ThisTurnEventList.OfType<Drew>().Count(x => x.Player == player && x.Card is not null) != 1)
            return;
        if (Forbidden(player, obj) || !BesidesManaPayable(cost, player, card) || !KeywordCastPayable(obj, player, cost) || !TargetsAvailable(SpellSlots(obj.Card), player, card))
            return;
        if (Decide(new YesNo(player, $"Miracle: cast {obj.Card.Name} for {CostText(cost)}?")).Yes)
            Cast(card, player, 0, alternative: MiracleCast);
    }

    static readonly Cost _jumpStartCost = new ActionCost(new Discard(new PlayerSelector(PlayerKind.You), new Fixed(1)));

    /// <summary>"A creature that shares a creature type with it" of prowl: a changeling, dealing the damage or cast, is of every type.</summary>
    static bool SharesProwlType(CardDefinition card, Characteristics dealer) =>
        card.Subtypes.Any(dealer.IsOfNamedType) || card.Keywords.Contains("Changeling") && (dealer.HasKeyword("Changeling") || dealer.Subtypes.Count > 0);

    /// <summary>Sneak's other cost: returning an unblocked attacker you control to its owner's hand.</summary>
    static readonly Cost _sneakReturn = new ActionCost(new ChangeZone(
        new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Qualifiers: [new Qualifier("Unblocked", Vocabulary: "CombatState")], Controller: new Controlled(new PlayerSelector(PlayerKind.You)))),
        new ZoneRef(nameof(Zone.Hand))));

    /// <summary>
    /// Whether a keyword cost's condition holds: surge once you've cast another spell this turn, spectacle once an opponent has
    /// lost life, prowl once a creature you control sharing a creature type with the card has dealt combat damage to a player, freerunning once an assassin you control has.
    /// </summary>
    bool KeywordCastAllowed(int index, PlayerId player, CardDefinition card = null) =>
        index switch
        {
            SurgeCast => State.ThisTurnEventList.OfType<SpellCast>().Any(x => x.Item.Controller == player),
            SpectacleCast => State.ThisTurnEventList.OfType<LifeChanged>().Any(x => x.Delta < 0 && x.Player != player),
            ProwlCast => card is not null && State.ThisTurnEventList.OfType<DamageDealt>().Any(x => x.Combat && x.Target.IsPlayer && x.Source is { } dealer
                && (State.Object(dealer) ?? State.LastKnownOf(dealer)) is { } by && by.Controller == player && SharesProwlType(card, Characteristics.Of(State, by))),
            FreerunningCast => State.ThisTurnEventList.OfType<DamageDealt>().Any(x => x.Combat && x.Target.IsPlayer && x.Source is { } runner
                && (State.Object(runner) ?? State.LastKnownOf(runner)) is { } by && by.Controller == player && Characteristics.Of(State, by).IsOfNamedType("Assassin")),
            _ => true,
        };

    /// <summary>Web-slinging's other cost: returning a tapped creature you control to its owner's hand.</summary>
    static readonly Cost _webSlingingReturn = new ActionCost(new ChangeZone(
        new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Qualifiers: [new Qualifier("Tapped", Vocabulary: "TapState")], Controller: new Controlled(new PlayerSelector(PlayerKind.You)))),
        new ZoneRef(nameof(Zone.Hand))));

    /// <summary>
    /// The cards <paramref name="player"/> could cast for their sneak cost now: on their turn, once blockers are declared, with an
    /// unblocked attacker; from the hand, and from the graveyard where a permanent of theirs says so ("you may cast creature
    /// spells from your graveyard using their sneak abilities"), with the sneak the card has there.
    /// </summary>
    IEnumerable<LegalAction> SneakActions(PlayerId player)
    {
        if (State.Step != Step.DeclareBlockers || State.ActivePlayer != player || !AdditionalPayable(_sneakReturn, player, default, 0))
            yield break;
        var fromGraveyard = Characteristics.StaticEffects(State).Where(x => x.Source.Controller == player && x.Effect is MayPlayFrom from && SneakFromGraveyard(from))
            .Select(x => (Permission: (MayPlayFrom)x.Effect, x.Source)).ToList();
        IEnumerable<GameObject> graveyard = fromGraveyard.Count == 0 ? [] : State.Player(player).Graveyard.Select(State.Object)
            .Where(x => x is not null && fromGraveyard.Any(p => p.Permission.Plays.Any(play => PlayableBy(play, x, player, p.Source.Id))));
        foreach (var obj in State.Player(player).Hand.Select(State.Object).Where(x => x is not null).Concat(graveyard).ToList())
            if (KeywordCost(WithGranted(obj), "Sneak") is { } cost && !Forbidden(player, obj) && BesidesManaPayable(cost, player, obj.Id) && KeywordCastPayable(obj, player, cost)
                && TargetsAvailable(SpellSlots(obj.Card), player, obj.Id))
                yield return new CastSpell(obj.Id, 0, Alternative: SneakCast);
    }

    static readonly Cost _retraceCost = new ActionCost(new Discard(new PlayerSelector(PlayerKind.You), new Fixed(1),
        new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], Qualifiers: [new Qualifier("Land", Vocabulary: "CardType")])));

    /// <summary>The ways <paramref name="obj"/> in the graveyard could be cast by escape or retrace now.</summary>
    IEnumerable<LegalAction> GraveyardCastActions(GameObject obj, PlayerId player, bool sorcerySpeed)
    {
        if (!AsInGraveyardOf(player, obj) || Forbidden(player, obj) || !(sorcerySpeed || obj.Card.IsInstant || obj.Card.Keywords.Contains("Flash"))
            || !TargetsAvailable(SpellSlots(obj.Card), player, obj.Id))
            yield break;
        // "Mayhem (You may play this card from your graveyard if you discarded it this turn)" on a land (Oscorp Industries): played, not cast.
        if (obj.Card.IsLand)
        {
            if (obj.Card.Keywords.Contains("Mayhem") && sorcerySpeed && State.Player(player).LandsPlayedThisTurn < LandPlays(player) && State.ThisTurnEventList.OfType<Discarded>().Any(x => x.Card == obj.Id))
                yield return new PlayLand(obj.Id);
            yield break;
        }
        // Its own escape, or one it's given there ("each nonland card in your graveyard has escape", Underworld Breach).
        if (KeywordCost(WithGranted(obj), "Escape") is { } escape && BesidesManaPayable(escape, player, obj.Id) && KeywordCastPayable(obj, player, escape))
            yield return new CastSpell(obj.Id, 0, Alternative: EscapeCast);
        // Its own retrace, or one it's given there ("Merfolk and Druid cards in your graveyard have retrace").
        if ((obj.Card.Keywords.Contains("Retrace") || GrantedInZone(State, obj).Any(x => x.Keyword == "Retrace")) && CanAffordToCast(obj, player) && AdditionalPayable(_retraceCost, player, obj.Id, 0))
            yield return new CastSpell(obj.Id, 0, Alternative: RetraceCast);
        // Its own jump-start, or one it's given there ("each instant and sorcery card in your graveyard that's exactly two colors has jump-start").
        if ((obj.Card.Keywords.Contains("JumpStart") || Characteristics.Of(State, obj).HasKeyword("JumpStart")) && CanAffordToCast(obj, player) && AdditionalPayable(_jumpStartCost, player, obj.Id, 0))
            yield return new CastSpell(obj.Id, 0, Alternative: JumpStartCast);
        // Harmonize: from the graveyard for its harmonize cost, less the power of a creature tapped for it.
        if (HarmonizeCostOf(obj) is { } harmonize && HarmonizePayable(obj, player, harmonize))
            yield return new CastSpell(obj.Id, 0, Alternative: HarmonizeCast);
        // Mayhem: from the graveyard for its mayhem cost, if it was discarded this turn; its own, or one it's given there
        // ("each nonland card in your graveyard has mayhem. the mayhem cost is equal to its mana cost").
        if (KeywordCost(WithGranted(obj), "Mayhem") is { } mayhem && State.ThisTurnEventList.OfType<Discarded>().Any(x => x.Card == obj.Id) && BesidesManaPayable(mayhem, player, obj.Id) && KeywordCastPayable(obj, player, mayhem))
            yield return new CastSpell(obj.Id, 0, Alternative: MayhemCast);
    }

    /// <summary>Whether the harmonize cost could be paid with the mana at hand, once reduced by the greatest power among the caster's untapped creatures.</summary>
    bool HarmonizePayable(GameObject obj, PlayerId player, Cost cost)
    {
        if (cost is not PayMana symbols)
            return false;
        var harmonize = ManaCost.Parse(string.Concat(symbols.Symbols)).WithX(0);
        var biggest = State.Battlefield.Where(x => x.Controller == player && !x.Tapped).Select(x => Characteristics.Of(State, x)).Where(x => x.IsCreature).Select(x => x.Power).DefaultIfEmpty(0).Max();
        return ManaPayment.CanPay(State, player, CostToCast(obj, player, harmonize.AdjustGeneric(-Math.Max(0, biggest)).Plus(RequiredAdditionalMana(obj, player)), null), HasConvoke(obj, obj.Card, player), new ManaPayment.Purpose(Spell: obj));
    }

    /// <summary>Harmonize, as the spell is cast: the caster may tap a creature they control, and the harmonize cost less that creature's power is what's paid.</summary>
    bool PlanHarmonize(GameObject obj, PlayerId player, Cost cost, ref ManaCost mana)
    {
        if (cost is not PayMana symbols)
            return false;
        var harmonize = ManaCost.Parse(string.Concat(symbols.Symbols)).WithX(0);
        var untapped = State.Battlefield.Where(x => x.Controller == player && !x.Tapped && Characteristics.Of(State, x) is { IsCreature: true, Power: > 0 }).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        if (untapped.Count > 0 && Decide(new YesNo(player, $"Harmonize: tap a creature to reduce the cost of {obj.Card.Name} by its power?")).Yes
            && Decide(new ChooseTargets(player, "Harmonize: tap a creature", untapped, 1, 1)).FirstOffered(untapped) is { } picked && State.Object(picked.Object.Value) is { } tapped)
        {
            Tap(tapped.Id);
            harmonize = harmonize.AdjustGeneric(-Math.Max(0, Characteristics.Of(State, tapped).Power));
        }
        mana = mana.Plus(harmonize);
        return true;
    }

    /// <summary>Split second: while a spell with it is on the stack, players can't cast spells or activate abilities other than mana abilities.</summary>
    bool SplitSecond() =>
        State.Stack.Any(x => x.Kind == StackKind.Spell && (x.Spell ?? x.Source) is { } id && State.Object(id) is { } spell && (SpellHas(State, spell, "SplitSecond", x.Controller) || SplitSecondAsCast(spell)));

    bool IsManaAbility(ActivateAbility activate) =>
        State.Object(activate.Source) is { } obj && Characteristics.AbilitiesOf(State, obj).ElementAtOrDefault(activate.Index) is ActivatedAbility { Effect: var effect } && IsManaEffect(effect);

    /// <summary>Totem armor: if a creature an aura with it enchants would be destroyed, its damage is removed and the aura is destroyed instead: of several, the one its controller chooses.</summary>
    bool TotemArmorSaves(ObjectId creature)
    {
        var umbras = State.Battlefield.Where(x => x.AttachedTo == creature && Characteristics.Of(State, x).HasKeyword("TotemArmor")).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        if (umbras.Count == 0)
            return false;
        var umbra = umbras.Count == 1 ? umbras[0]
            : Decide(new ChooseTargets(State.Object(creature).Controller, $"Choose the aura to destroy instead of {State.Object(creature).Card.Name}", umbras, 1, 1)).FirstOffered(umbras, umbras[0]);
        Emit(new DamageRemovedFrom(creature));
        Destroy(umbra.Object.Value);
        return true;
    }
}

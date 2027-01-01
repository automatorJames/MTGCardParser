namespace MTGEngine.Core;

/// <summary>
/// Permission to play a card from somewhere other than the hand: "exile the top card of your library; until end of
/// turn, you may play that card". Good while the card stays where it was put (its zone-change count is unchanged)
/// and until the turn it expires after; <see cref="Free"/> casts it without paying its mana cost.
/// </summary>
/// <param name="Extra">A cost paid in addition to the spell's others: "by paying 1 life in addition to their other costs".</param>
/// <param name="Once">The permanent whose permission this is, when it may be used only once each turn.</param>
/// <param name="If">"… if you control a kavu": what must hold for it to be used, judged from <paramref name="Source"/>.</param>
/// <param name="Rider">"If that spell would be put into your graveyard, exile it instead": set up on the spell cast under it.</param>
/// <param name="SourceZoneChanges">"For as long as Intet remains on the battlefield": good only while <paramref name="Source"/> is the permanent it was (this zone-change count) on the battlefield; -1 for no such limit.</param>
public sealed record PlayPermission(ObjectId Card, PlayerId Player, int ZoneChangeCount, int? ExpiresAfterTurn, bool Free, bool AnyMana = false, ManaCost Cost = null, bool ForLife = false, Cost Extra = null, ObjectId? Once = null, Condition If = null, ObjectId? Source = null, int SourceZoneChanges = -1, SpellRider Rider = null, bool AsAdventure = false, bool LandsEnterTapped = false, bool OneOf = false, ObjectFilter WaivedIfTargeting = null, int FromTurn = 0)
{
    /// <summary>Whether the once-a-turn use is the lands' own ("play a land and cast a spell": one of each).</summary>
    public bool OnceForLands { get; init; }

    /// <summary>"For each nonland card type, you may cast a spell of that type from among the exiled cards" (Aminatou's Augury): one for each type (Game.TypesLeft).</summary>
    public bool PerCardType { get; init; }

    /// <summary>"With mana value 2 or less": the largest X a card with {X} in its cost may be cast for; null for any.</summary>
    public int? MostX { get; init; }

    /// <summary>"With mana value 4 or greater": the least X such a card may be cast for.</summary>
    public int LeastX { get; init; }

    /// <summary>"You may cast that card", never play it as a land (a modal double-faced card's land face).</summary>
    public bool CastOnly { get; init; }

    /// <summary>"A permanent spell of each permanent type from your graveyard": the permanent that allows one for each type.</summary>
    public ObjectId? PerPermanentTypeOf { get; init; }

    /// <summary>"You may spend colorless mana as though it were mana of any color to cast that spell" (Abstruse Appropriation).</summary>
    public bool ColorlessAsAny { get; init; }

    /// <summary>"Until end of combat on your next turn": the turn it was granted in and whose next turn that is; not after combat on it.</summary>
    public (int Turn, PlayerId Whose)? ThroughCombatAfter { get; init; }

    /// <summary>Which of the grants in force a "one of those cards" is of: a card played under it ends that grant alone.</summary>
    public int Grant { get; init; }

    /// <summary>"By waterbending {x} rather than paying its mana cost" (Hama, the Bloodbender): the cost is one that artifacts and creatures tapped help pay.</summary>
    public bool Waterbent { get; init; }

    /// <summary>"Up to two of those cards": how many cards may still be played under that grant.</summary>
    public int Left { get; init; } = 1;
}

/// <summary>A rule about combat a permanent has: "can't be blocked by walls", "can't attack unless defending player controls a swamp", "can't block alone".</summary>
public sealed record CombatRule(string Cant, Selector By, Condition If, IReadOnlyList<string> Modifiers, string Recipient, ObjectId Source, PlayerId Controller)
{
    /// <summary>The fewest blockers "can't be blocked except by N or more creatures" allows, and the most "can't be blocked by more than N" allows.</summary>
    public (int Min, int Max) BlockerCount =>
        By switch
        {
            ObjectSelector { Count: Fixed { Value: var least } } => (least, int.MaxValue),
            ObjectSelector { Count: Bound { Comparison: Comparison.Greater, Value: Fixed { Value: var most } } } => (0, most),
            _ => (0, int.MaxValue),
        };

    /// <summary>Whether <see cref="By"/> limits which creatures (rather than how many).</summary>
    public bool LimitsWhich => By is Self or PinnedTargets || By is ObjectSelector { Count: null } || By is Union { Members: { Count: > 0 } } union && union.Members.All(x => x is Self or PinnedTargets or ObjectSelector { Count: null });
}

public sealed partial class Game
{
    /// <summary>"You may play that card this turn": a permission for each card, or for "without paying its mana cost" with no duration, the chance to cast it now.</summary>
    /// <summary>"If you cast a spell this way, pay life equal to its mana value rather than pay its mana cost": the cost a permission is used for.</summary>
    public static bool LifeForMana(Cost cost) => cost is PayLife { Amount: CharacteristicOf { Characteristic: "ManaValue" } };

    /// <param name="must">"The player casts it without paying its mana cost if able": cast whenever it can be, not asked.</param>
    /// <param name="rider">"If that spell would be put into your graveyard, exile it instead": set up on each spell cast under the play.</param>
    /// <summary>Set while a "you may cast … without paying its mana cost" already answered yes is carried out.</summary>
    internal bool FreeCastAgreed;

    /// <summary>"You may cast it", with its costs to pay and no time named: cast as the ability resolves or not at all (rule 608.2g), whatever its type.</summary>
    internal bool CastingNow;

    /// <summary>"… and mana of any type can be spent to cast it", of what is cast now.</summary>
    internal bool CastingNowAnyMana;

    /// <summary>Casts one or each of <paramref name="cards"/> now, for its costs, as the effect naming them resolves (<see cref="CastingNow"/>).</summary>
    /// <summary>The permission the spell being cast now, as an ability resolves, is cast under: its cost is the one to pay, from a hand too.</summary>
    PlayPermission CastingNowUnder;

    void CastNowForCosts(PlayCard play, IReadOnlyList<ObjectId> cards, PlayerId player, EffectContext ctx, SpellRider rider, bool oneOf)
    {
        PlayPermission For(GameObject obj) => new(obj.Id, player, obj.ZoneChangeCount, State.Turn, false, AnyMana: CastingNowAnyMana, Cost: SuspendCostInstead(play.ByPaying, obj) ?? ItsCostLess(play.ByPaying, obj) ?? FixedX(InsteadOfManaCost(play.ByPaying), ctx),
            ForLife: LifeForMana(play.ByPaying), Extra: play.Extra ?? (play.ByPaying is ActionCost ? play.ByPaying : null), Source: ctx.Source, Rider: rider) { Waterbent = Waterbends(play.ByPaying) };
        bool CastableAs(GameObject face) => face is { Card.IsLand: false, Zone: not (Zone.Battlefield or Zone.Stack) } && !Forbidden(player, face)
            && TargetsAvailable(SpellSlots(face.Card), player, face.Id) && ModesAvailable(face.Card, player, face.Id) && CanAffordToCast(face, player, For(face));
        // A modal card's back, an adventure, a split card's other half or a room's second door is cast as well as the front (712.11b, 715.3, 709.3).
        List<(GameObject Face, int Way)> Faces(ObjectId id) => State.Object(id) is not { } card ? []
            : [.. new[] { (Face: card, Way: -1) }.Concat(HasBackToPlay(card) ? [(AsBackFace(card), BackFaceCast)] : []).Where(x => CastableAs(x.Face))];
        bool Castable(ObjectId id) => Faces(id).Count > 0;
        var open = cards.Where(Castable).ToList();
        if (oneOf && open.Count > 1)
            open = [open[Math.Clamp(Decide(new ChooseOne(player, "Cast which?", open.Select(id => State.Object(id).Card.Name).ToImmutableList())).Index, 0, open.Count - 1)]];
        foreach (var id in open)
        {
            // (The "you may" before it asked already when there is one to cast.)
            if (State.Object(id) is not { } obj || !Castable(id) || open.Count > 1 && !Decide(new YesNo(player, $"Cast {obj.Card.Name}?")).Yes)
                continue;
            var faces = Faces(id);
            var (face, way) = faces[faces.Count == 1 ? 0 : Math.Clamp(Decide(new ChooseOne(player, "Cast which face?", [.. faces.Select(x => x.Way == -1 ? x.Face.Card.Name.Split(" // ")[0] : x.Face.Card.Name)])).Index, 0, faces.Count - 1)];
            var permission = For(face);
            Emit(new PermissionGranted(permission));
            var maxX = XCostOf(face.Card).X == 0 ? 0 : PayableX(face, player, MaxXReduced(face, player, permission.Cost ?? face.Card.ManaCost));
            var outer = CastingNowUnder;
            CastingNowUnder = permission;
            Cast(id, player, maxX, alternative: way);
            CastingNowUnder = outer;
            RideSpell(id, player, rider, ctx.Source);
        }
    }

    public void GrantPlay(PlayCard play, IReadOnlyList<ObjectId> cards, PlayerId player, EffectContext ctx, bool indefinite = false, bool must = false, SpellRider rider = null, bool asAdventure = false, bool oneOf = false, int most = 1)
    {
        // "Copy that card. You may cast the copy": a copy of a card is cast now, as the effect resolves, or not at all (rule 707.12).
        if (cards.Any(id => State.Object(id) is { } made && IsCardCopy(made)))
        {
            foreach (var id in cards.Where(id => State.Object(id) is { } made && IsCardCopy(made)).ToList())
                CastCardCopy(id, player, play, must, rider, ctx.Source);
            cards = cards.Where(id => State.Object(id) is { } other && !IsCardCopy(other)).ToList();
            if (cards.Count == 0)
                return;
        }
        if (play.Free && play.Duration is null)
        {
            foreach (var id in cards)
            {
                var obj = State.Object(id);
                // "You may play that card without paying its mana cost" (Windbrisk Heights, Djinn of Wishes) with a land: played, on the
                // player's own turn with a land play left; where the words are "cast", never.
                if (obj is { Card.IsLand: true, Zone: not (Zone.Battlefield or Zone.Stack) } && play.CastOnly != true && play.Card is not Self)
                {
                    if (State.ActivePlayer != player || State.Player(player).LandsPlayedThisTurn >= LandPlays(player) || Forbidden(player, obj)
                        || !(must || FreeCastAgreed && cards.Count == 1 || Decide(new YesNo(player, $"Play {obj.Card.Name}?")).Yes))
                        continue;
                    Take(new PlayLand(id), player);
                    if (oneOf)
                        break;
                    continue;
                }
                if (obj is null || obj.Card.IsLand || obj.Zone is Zone.Battlefield or Zone.Stack)
                    continue;
                // Unable: no legal targets, or a rule that forbids casting it ("can't cast creature spells").
                var front = TargetsAvailable(SpellSlots(obj.Card), player, id) && !Forbidden(player, obj);
                // "You may cast that card without paying its mana cost" of a modal double-faced card (Bring to Light finding
                // Selfless Glyphweaver // Deadly Vanity): either face may be cast (rule 712.11b).
                var back = obj.Card is { BackCastableFromHand: true, Back: { IsLand: false } backFace } && !obj.Transformed && obj.Card.Layout != CardLayout.Split
                    && !Forbidden(player, AsBackFace(obj)) && TargetsAvailable(SpellSlots(backFace), player, id);
                if (!front && !back)
                    continue;
                // (The "you may" before it already asked whether to: Interpreter's Optional sets FreeCastAgreed.)
                var agreed = must || FreeCastAgreed && cards.Count == 1;
                var asBack = false;
                if (front && back)
                {
                    List<string> faces = [obj.Card.Name, obj.Card.Back.Name];
                    if (!agreed)
                        faces.Add("Don't cast");
                    var pick = Math.Clamp(Decide(new ChooseOne(player, "Cast which face without paying its mana cost?", faces.ToImmutableList())).Index, 0, faces.Count - 1);
                    if (pick == 2)
                        continue;
                    asBack = pick == 1;
                }
                else
                {
                    asBack = back;
                    var name = asBack ? obj.Card.Back.Name : obj.Card.Name;
                    if (!agreed && !Decide(new YesNo(player, $"Cast {name} without paying its mana cost?")).Yes)
                        continue;
                }
                Cast(id, player, 0, free: true, alternative: asBack ? BackFaceCast : -1);
                RideSpell(id, player, rider, ctx.Source);
                // "You may cast one of those two cards without paying its mana cost": the first taken, no more.
                if (oneOf)
                    break;
            }
            return;
        }

        if (CastingNow && play.Duration is null)
        {
            CastNowForCosts(play, cards, player, ctx, rider, oneOf);
            return;
        }

        // ("Until your next turn": the turn of whoever's ability grants it, not of the player it's granted to.)
        // "For each of those cards, its owner may play it until the end of their next turn" (Suspend Aggression): their own next turn, whoever grants it.
        var until = play.Duration is UntilPhase { Phase: { Phase: "Turn", Part: "End", Next: true, Whose: PlayerSelector { Kind: PlayerKind.ThatPlayer or PlayerKind.OwnerOf or PlayerKind.ControllerOf } or Reference } }
            ? Interpreter.UntilEndOfNextTurnOf(player)
            // "Until that player's next end step, they may play that card" (Casey & Raph, Hotheads): theirs.
            : play.Duration is UntilPhase { Phase: { Phase: "EndStep", Next: true, Whose: PlayerSelector { Kind: PlayerKind.ThatPlayer } or Reference } } ? Interpreter.UntilNextEndStepOf(player)
            : Interpreter.UntilTurn(play.Duration, State, ctx?.Controller ?? player);
        // "You may play that card for as long as it remains exiled": no end of turn (the card's own zone-change count ends
        // it). "… for as long as you control Lightning", "… for as long as Intet remains on the battlefield": likewise, but
        // only while that holds of the permanent it was granted by - that object, not a new one.
        var (lasting, sourceZoneChanges) = (play.If, -1);
        if (!indefinite && play.Duration is While { Condition: var holds })
        {
            indefinite = true;
            if (holds is Did { Effect: Remains { Objects: Self, State: "OnTheBattlefield" } } or Controls { Objects: Self }
                && ctx.Source is { } granter && State.Object(granter) is { Zone: Zone.Battlefield } holder)
                sourceZoneChanges = holder.ZoneChangeCount;
            // (Remaining somewhere is a zone-change count; anything else is judged as the permission is used.)
            // "For as long as you control Hama, you may cast the exiled card during your turn": both, the stated one and the lasting one.
            if (holds is not Did { Effect: Remains })
                lasting = lasting is null ? holds : new And([lasting, holds]);
        }
        // "During your next turn, you may play that card" (Galvanic Relay): from the turn after this one, through the end of
        // the granting player's next turn, on that player's turn only.
        var fromTurn = 0;
        if (play.Duration is DuringPhase { Phase: { Phase: "Turn", Next: true, Whose: null or PlayerSelector { Kind: PlayerKind.You } } nextTurn })
        {
            until = Interpreter.UntilEndOfNextTurnOf(ctx?.Controller ?? player);
            fromTurn = State.Turn + 1;
            var yours = new ItsPhase(nextTurn with { Next = false, Whose = new PlayerSelector(PlayerKind.You) });
            lasting = lasting is null ? yours : new And([lasting, yours]);
        }
        // "Until end of combat on your next turn, you may play that card": through that turn, but not after combat on it.
        (int, PlayerId)? throughCombat = null;
        if (play.Duration is UntilPhase { Phase: { Phase: "EndOfCombat", Next: true, Whose: PlayerSelector { Kind: PlayerKind.You } } })
        {
            until = Interpreter.UntilEndOfNextTurnOf(ctx?.Controller ?? player);
            throughCombat = (State.Turn, ctx?.Controller ?? player);
        }
        int? expires = indefinite ? null : until is null or -1 ? State.Turn : until;
        // "Until you exile another card with this enchantment": revoke previous play permissions granted by this source.
        if (play.Duration is UntilPhase { Phase.Phase: "AnotherExiledWithThis" } && ctx.Source is { } revoking)
        {
            Emit(new PermissionRevoked(revoking));
            expires = null;
        }
        var grant = oneOf ? State.PermissionList.Select(x => x.Grant).DefaultIfEmpty().Max() + 1 : 0;
        foreach (var id in cards)
            if (State.Object(id) is { } obj && obj.Zone is not (Zone.Battlefield or Zone.Stack))
                Emit(new PermissionGranted(new PlayPermission(id, player, obj.ZoneChangeCount, expires, play.Free, Cost: SuspendCostInstead(play.ByPaying, obj) ?? ItsCostLess(play.ByPaying, obj) ?? FixedX(InsteadOfManaCost(play.ByPaying), ctx),
                    ForLife: LifeForMana(play.ByPaying), Extra: UnlessTargeting(play.Extra).Extra ?? (play.ByPaying is ActionCost ? play.ByPaying : null), WaivedIfTargeting: UnlessTargeting(play.Extra).Waived, LandsEnterTapped: play.LandsEnterTapped, If: lasting, Source: ctx.Source, SourceZoneChanges: sourceZoneChanges, Rider: rider, AsAdventure: asAdventure, OneOf: oneOf && ctx.Source is not null, FromTurn: fromTurn) { ThroughCombatAfter = throughCombat, PerCardType = play.OnePerCardType == true, CastOnly = play.CastOnly ?? play.Card is Self, Grant = grant, Left = most, Waterbent = Waterbends(play.ByPaying) }));
    }

    /// <summary>
    /// "If that spell doesn't target a creature you control, it costs {8} more to cast this way": the extra mana, and what a target
    /// of the spell's waives it; for any other extra, that extra and no waiver.
    /// </summary>
    public static (Cost Extra, ObjectFilter Waived) UnlessTargeting(Cost extra) =>
        extra is ActionCost { Action: Conditional { If: IsKind { Negated: true, Object: Self, Qualified.With: [Targeting { Target: ObjectSelector { Filter: { } waived } }] }, Then: PayCost { Cost: PayMana more }, Else: null } }
            ? (more, waived)
            : (extra, null);

    /// <summary>
    /// "If that spell would be put into your graveyard, exile it instead": the replacement set up on <paramref name="spell"/>
    /// just cast under a play that carries it, held for that object on the stack (a spell is a new object, rule 400.7), when
    /// it's one of the spells the rider names ("if an instant or sorcery spell cast this way …").
    /// </summary>
    void RideSpell(ObjectId spell, PlayerId player, SpellRider rider, ObjectId? source)
    {
        if (rider is null || State.Object(spell) is not { Zone: Zone.Stack } cast)
            return;
        if (rider.Spells is { } named && !Filters.Matches(State, named with { Zone = null }, cast, player, source))
            return;
        // "If you do, it enters with a finality counter on it": carried on to the permanent it becomes.
        if (rider.Entering is { } entering)
        {
            Emit(new EntryRiderAdded(new EntryRider(cast.Id, cast.ZoneChangeCount, [.. entering], rider.Tapped)));
            // "… and is a vampire in addition to its other types" (The Tomb of Aclazotz): the spell already is.
            foreach (var aspect in entering.OfType<BecomesAspect>())
                if (TypeChange.OfAspects(aspect.Aspects, aspect.InAddition, cast) is { } change)
                    Emit(new TemporaryEffectAdded(new TemporaryEffect(cast.Id, 0, 0, [], null, TypeChange: change)));
            return;
        }
        Emit(new ZoneReplacementCreated(new ZoneReplacement("IsPutIntoAGraveyard", [(cast.Id, cast.ZoneChangeCount)], rider.To, null, Position: rider.Position)));
    }

    /// <summary>The rider of the permission <paramref name="cast"/> is made under, if any: one for that card, free when the cast is.</summary>
    SpellRider RiderOf(CastSpell cast, PlayerId player) =>
        ByPermission(cast) ? PermissionsOf(cast, player).Select(x => x.Rider).FirstOrDefault(x => x is not null) : null;

    /// <summary>
    /// Whether <paramref name="cast"/> is made by a permission to play the card from where it is, for its mana cost or an
    /// alternative one, as either face; not by a keyword of the card's own that works there (flashback, escape, aftermath).
    /// </summary>
    bool ByPermission(CastSpell cast) =>
        State.Object(cast.Card) is { Zone: not (Zone.Hand or Zone.Battlefield or Zone.Stack) } obj
        && (cast.Alternative is -1 or >= 0 or FaceDownCast || cast.Alternative == BackFaceCast && obj.Card.Back?.Keywords.Contains("Aftermath") != true);

    /// <summary>The permissions <paramref name="cast"/> could be made under: for that card as the face it's cast as, free when the cast is.</summary>
    IEnumerable<PlayPermission> PermissionsOf(CastSpell cast, PlayerId player) =>
        (CastsBack(cast.Alternative) ? PermittedBacks(player) : cast.Alternative == FaceDownCast ? PermittedFaceDown(player) : Permitted(player).Concat(StaticPermitted(player))).Where(x => x.Card.Id == cast.Card && x.Permission.Free == cast.Free).Select(x => x.Permission);

    /// <summary>The permission a cast is made under, as the face it's cast as; null for none.</summary>
    PlayPermission PermissionOf(CastSpell cast, PlayerId player) => CastsBack(cast.Alternative) || cast.Alternative == FaceDownCast ? PermissionsOf(cast, player).FirstOrDefault()
        // (A card may be castable for its cost and, for a time, for nothing: the permission the cast is made under, Court of Locthwain.)
        : PermissionsOf(cast, player).FirstOrDefault() ?? PermissionFor(cast.Card, player);

    /// <summary>Set while the static permissions are asked about the back faces of cards: "creature spells from your graveyard" judged by the face that would be cast.</summary>
    bool _permittingBacks;

    static bool HasBackToPlay(GameObject obj) => obj is { Transformed: false, Card: { BackCastableFromHand: true, Back: not null } };

    /// <summary>The cards <paramref name="player"/> may play from elsewhere than their hand as their back face (a split card's second half, a Room's second door).</summary>
    List<(PlayPermission Permission, GameObject Card)> PermittedBacks(PlayerId player)
    {
        _permittingBacks = true;
        try
        {
            return Permitted(player).Concat(StaticPermitted(player)).Where(x => HasBackToPlay(x.Card)).ToList();
        }
        finally
        {
            _permittingBacks = false;
        }
    }

    /// <summary>The rider an emblem holds beside its permission ("if a spell cast this way would be put into your graveyard, exile it instead"), if any.</summary>
    SpellRider HeldRider(GameObject source) =>
        source.Card.Abilities.Concat(State.Temporary.Where(x => x.Target == source.Id && x.ActiveIn(State)).SelectMany(x => x.Abilities ?? [])).OfType<RiddenAbility>().Select(x => x.Rider).FirstOrDefault();

    /// <summary>
    /// "You may cast the copy by paying {1} rather than paying its mana cost": the mana paid instead; "by discarding a card rather
    /// than paying its mana cost": no mana, the discard paid as the permission's further cost.
    /// </summary>
    /// <summary>"By waterbending {x} rather than paying its mana cost, where x is its mana value": X as the variable stood when the permission was granted.</summary>
    static ManaCost FixedX(ManaCost cost, EffectContext ctx) => cost is { X: > 0 } open ? open.WithX(ctx.X) : cost;

    /// <summary>"You may cast the copy. That copy costs {2} less to cast": the card's own mana cost, that much generic mana less; null for any other cost.</summary>
    static ManaCost ItsCostLess(Cost cost, GameObject obj) =>
        cost is PayManaCostOf { Of: ObjectSelector { Quantifier: Quantifier.Those } or Self or Reference, Less: { Count: > 0 } less } && less.All(x => int.TryParse(x.Trim('{', '}'), out _))
            ? obj.Card.ManaCost.AdjustGeneric(-less.Sum(x => int.Parse(x.Trim('{', '}'))))
            : null;

    /// <summary>Whether a permission is one "for as long as you control" the permanent that gave it, which ends for good as control of it is lost (611.2b).</summary>
    internal static bool WhileControlling(Condition condition) =>
        condition is Controls { Objects: Self, Negated: false } || condition is And { Conditions: { } all } && all.Any(WhileControlling);

    /// <summary>Whether a play's cost is "its mana cost, less generic mana" (<see cref="ItsCostLess"/>).</summary>
    public static bool CostsLess(Cost cost) =>
        cost is PayManaCostOf { Of: ObjectSelector { Quantifier: Quantifier.Those } or Self or Reference, Less: { Count: > 0 } less } && less.All(x => int.TryParse(x.Trim('{', '}'), out _));

    static ManaCost InsteadOfManaCost(Cost cost) =>
        cost switch
        {
            PayMana { Symbols: var symbols } => ManaCost.Parse(string.Concat(symbols)),
            KeywordCost { Keyword: { Keyword: "Waterbend", Cost: PayMana bent } } => InsteadOfManaCost(bent),
            ActionCost => ManaCost.Free,
            _ => null,
        };

    /// <summary>"Pay its suspend cost rather than its mana cost."</summary>
    static bool PaysSuspend(Cost cost) => cost is KeywordCost { Keyword.Keyword: "Suspend" };

    static ManaCost SuspendCostInstead(Cost cost, GameObject obj) => PaysSuspend(cost) && SuspendKeyword(obj.Card) is { } keyword ? SuspendCost(keyword) : null;

    /// <summary>The "rather than paying its mana cost" costs <see cref="GrantPlay"/> carries out.</summary>
    public static bool PaidInstead(Cost cost) => LifeForMana(cost) || PaysSuspend(cost) || Waterbends(cost) || cost is PayMana || cost is ActionCost { Action: Discard { Count: Fixed, AtRandom: false, UpTo: false } };

    /// <summary>
    /// "You may cast spells from your hand without paying their mana costs" (Omniscience), "you may cast dragon spells without paying
    /// their mana costs", "… spells with mana value less than or equal to the number of lands you control …": whether a permanent
    /// <paramref name="player"/> controls lets <paramref name="obj"/>, in their hand, be cast free.
    /// </summary>
    bool FreeCastGranted(GameObject obj, PlayerId player) => FreeCastGrant(obj, player).Free;

    /// <summary>
    /// The free cast a permanent's standing permission gives <paramref name="obj"/>, in <paramref name="player"/>'s hand:
    /// a permanent of theirs ("you may cast …"), or any permanent whose permission is any player's ("any player may cast
    /// creature spells with mana value 3 or less without paying their mana costs", "the first spell each player casts during
    /// each of their turns may be cast without paying its mana cost"). <c>Flash</c> when the permission lets it be cast
    /// that way as though it had flash ("… and as though they had flash"), which holds only for the free cast.
    /// </summary>
    (bool Free, bool Flash) FreeCastGrant(GameObject obj, PlayerId player)
    {
        if (obj.Zone != Zone.Hand || obj.Card.IsLand)
            return default;
        var (free, flash) = (false, false);
        // (An emblem likewise: Tamiyo, Field Researcher's.)
        foreach (var holder in State.Battlefield.Concat(State.Emblems))
            foreach (var ability in Characteristics.Of(State, holder) is { Facts.CastsFree: true } traits ? traits.Abilities : [])
            {
                if (FreeCastPermission(ability) is not var (play, withFlash) || play.Card is not ObjectSelector { Filter: var spells })
                    continue;
                var anyone = play.Player is PlayerSelector { Kind: PlayerKind.AnyPlayer };
                if (!anyone && holder.Controller != player)
                    continue;
                // An any-player permission is read from the caster's side: "that player", "their turns" are whoever casts it.
                var ctx = new EffectContext(this, holder.Controller, holder.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)) with { Acting = anyone ? player : null };
                if (!Filters.Matches(State, (spells ?? new ObjectFilter()) with { Zone = null }, obj with { Zone = Zone.Stack, Controller = player }, holder.Controller, holder.Id, ctx: ctx))
                    continue;
                free = true;
                flash |= withFlash;
            }
        // "You may cast spells from your hand this turn without paying their mana costs": held by the player for the turn, whatever
        // became of the permanent that gave it.
        foreach (var held in State.Temporary.Where(t => t.Standing && t.ActiveIn(State) && t.WhileController == player && t.Abilities is { Count: > 0 }))
            foreach (var ability in held.Abilities)
                free |= FreeCastPermission(ability) is ({ Card: ObjectSelector { Filter: var cast } }, _)
                    && Filters.Matches(State, (cast ?? new ObjectFilter()) with { Zone = null }, obj with { Zone = Zone.Stack, Controller = player }, player, held.Target);
        return (free, flash);
    }

    /// <summary>
    /// A standing "you may cast … without paying their mana costs" the engine reads where casts are offered: yours, or any
    /// player's; alone, or with "and as though they had flash" (the permission and the flash, one sequence).
    /// </summary>
    public static (PlayCard Play, bool Flash)? FreeCastPermission(Ability ability) =>
        ability is EffectLine { Effect: Optional { Effect: var granted } }
        && (granted switch
        {
            PlayCard play => (play, false),
            Sequence { Steps: [PlayCard play, CastAsThoughFlash { Extra: null }] } => (play, true),
            _ => ((PlayCard)null, false),
        }) is ({ Free: true, From: null or "Hand", Card: ObjectSelector, Player: null or PlayerSelector { Kind: PlayerKind.You or PlayerKind.AnyPlayer } } found, var flash)
            ? (found, flash)
            : null;

    /// <summary>The permissions <paramref name="player"/> may use now: their card is still where it was when the permission was given.</summary>
    IEnumerable<(PlayPermission Permission, GameObject Card)> Permitted(PlayerId player) => Permitted(State, player);

    /// <summary>What is kept as a spell is cast as one of a type, "for each nonland card type", under what <paramref name="source"/> gave.</summary>
    public static string CastPerType(ObjectId source) => $"{CastPerTypePrefix}{source.Value}";
    public const string CastPerTypePrefix = "CastPerType:";

    /// <summary>The nonland card types of <paramref name="card"/> no spell has been cast as yet under what <paramref name="source"/> gave; none for a land.</summary>
    static ImmutableList<string> TypesLeft(GameState state, ObjectId source, PlayerId player, GameObject card, bool permanents = false)
    {
        if (card.Card.IsLand)
            return [];
        var used = state.ThisTurnEventList.OfType<ChoiceMade>().Where(x => x.Player == player && x.Prompt == CastPerType(source)).Select(x => x.Choice).ToHashSet();
        return card.Card.Types.Where(x => x != "Land" && !used.Contains(x) && (!permanents || x is "Artifact" or "Battle" or "Creature" or "Enchantment" or "Planeswalker")).Order(StringComparer.Ordinal).ToImmutableList();
    }

    /// <summary>The permanent of <paramref name="searcher"/>'s opponent with the static <typeparamref name="T"/> about searches, if there is one.</summary>
    internal GameObject WatchesSearches<T>(PlayerId searcher) where T : Effect =>
        State.Battlefield.FirstOrDefault(x => x.Controller != searcher && Characteristics.AbilitiesOf(State, x).Any(a => a is StaticAbility { Effect: T }));

    /// <summary>
    /// The permissions <paramref name="player"/> may use in <paramref name="state"/> (see the instance form), for a screen to
    /// show the cards they may play from exile ("you may play that card until the end of your next turn").
    /// </summary>
    public static IEnumerable<(PlayPermission Permission, GameObject Card)> Permitted(GameState state, PlayerId player) =>
        state.PermissionList
            .Where(x => x.Player == player)
            .Select(x => (Permission: x, Card: state.Object(x.Card)))
            // (A card in another player's hand: "you may play lands and cast spells from that player's hand this turn".)
            .Where(x => x.Card is not null && x.Card.ZoneChangeCount == x.Permission.ZoneChangeCount && x.Card.Zone is not (Zone.Battlefield or Zone.Stack) && !(x.Card.Zone == Zone.Hand && x.Card.Owner == player && !IsCardCopy(x.Card)))
            // "For as long as that card remains on top of your library … you may play that card": a card in a library only from its top.
            .Where(x => x.Card.Zone != Zone.Library || state.Player(x.Card.Owner).Library.FirstOrDefault() == x.Card.Id)
            .Where(x => x.Permission.SourceZoneChanges < 0 || x.Permission.Source is { } granter && state.Object(granter) is { Zone: Zone.Battlefield } holder && holder.ZoneChangeCount == x.Permission.SourceZoneChanges)
            .Where(x => x.Permission.FromTurn <= state.Turn)
            .Where(x => !x.Permission.PerCardType || x.Permission.Source is { } perType && TypesLeft(state, perType, player, x.Card).Count > 0)
            .Where(x => x.Permission.ThroughCombatAfter is not { } through || state.Turn == through.Turn || state.ActivePlayer != through.Whose || state.Step <= Step.EndCombat)
            .Where(x => x.Permission.If is not { } condition || Conditions.Evaluate(condition, EffectContext.Snapshot(state, player, x.Permission.Source ?? x.Card.Id)) == true);

    /// <summary>
    /// Whether the engine carries out a static "you may play from": yours, of cards from the top of your library ("you may
    /// play lands from the top of your library"), or a card's own from its graveyard or exile ("you may cast this card
    /// from your graveyard as long as you control a zombie").
    /// </summary>
    /// <summary>The choice recorded on a permanent whose once-each-turn permission has been used: the turn it was used in.</summary>
    public const string PermissionUsed = "PermissionUsedTurn";

    /// <summary>"By paying {b}{b} and sacrificing two creatures rather than paying its mana cost" (Scourge of Nel Toth): the mana, and what is paid with it.</summary>
    static (PayMana Mana, Cost More) ManaAndMore(Cost cost) =>
        cost is CompoundCost { Parts: [PayMana mana, var more] } && AdditionalFor(more) is { } paid ? (mana, paid) : default;

    /// <summary>"By paying 1 life in addition to their other costs", "by sacrificing a creature in addition to paying its other costs": the cost a permission adds; null for any other.</summary>
    public static Cost AdditionalFor(Cost cost) =>
        cost switch
        {
            PayLife { Amount: Fixed } or ActionCost { Action: MTGRulesIR.Model.Sacrifice { Objects: ObjectSelector } } => cost,
            // "By discarding two cards", "by exiling four instant and/or sorcery cards from your graveyard".
            ActionCost { Action: Discard { Count: Fixed, AtRandom: false } or Exile { Objects: ObjectSelector { Filter.Zone.Zone: nameof(Zone.Graveyard) } } } => cost,
            // "By removing six counters from among creatures you control" (Quilled Greatwurm).
            ActionCost { Action: RemoveCounters { Objects: ObjectSelector, Counters.Count: Fixed } } => cost,
            // "By paying 2 life and sacrificing an artifact or creature".
            CompoundCost { Parts: { Count: > 0 } parts } when parts.All(x => AdditionalFor(x) is not null) => cost,
            // "By foraging": exile three cards from your graveyard or sacrifice a Food (KeywordAbilities.CostOf).
            KeywordCost { Keyword.Keyword: "Forage" } => KeywordAbilities.CostOf(cost),
            _ => null,
        };

    /// <summary>
    /// "Once during each of your turns, you may cast an instant or sorcery spell from your hand without paying its mana
    /// cost", "… a spell from your hand or the top of your library …": a standing offer of a free cast on your turn.
    /// </summary>
    public static bool FreeOnYourTurn(MayPlayFrom from) =>
        from.Duration is DuringPhase { Phase: { Phase: "Turn", Whose: PlayerSelector { Kind: PlayerKind.You } } } && FreeOffer(from);

    /// <summary>The offer itself; a static effect in force has had its "during your turn" taken off (Characteristics.During).</summary>
    static bool FreeOffer(MayPlayFrom from) =>
        from is { Player: PlayerSelector { Kind: PlayerKind.You }, Free: true, Using: null, Plays.Count: > 0, Duration: null or MTGRulesIR.Model.DuringPhase }
        && from.Plays.All(x => x is { Verb: "Cast", What: ObjectSelector })
        && (from is { From.Zone: nameof(Zone.Hand), Among: null } || from is { From: null, Among: Union { Members: { Count: > 0 } members } } && members.All(x => FromHand(x) || FromLibraryTop(x)));

    static bool FromHand(Selector among) => among is ObjectSelector { Filter.Zone.Zone: nameof(Zone.Hand) };

    static bool FromLibraryTop(Selector among) =>
        among is ObjectSelector { Filter: { Zone.Zone: nameof(Zone.Library), Qualifiers: { } qualities } } && qualities.Any(x => x.Quality == "Top");

    /// <summary>Whether <paramref name="source"/>'s permission <paramref name="effect"/> is one it gives only once each turn (the limit follows the ability).</summary>
    bool OnceEachTurn(GameObject source, MayPlayFrom effect)
    {
        var abilities = Characteristics.AbilitiesOf(State, source);
        for (var i = 0; i + 1 < abilities.Count; i++)
            if (abilities[i] is StaticAbility { Effect: MayPlayFrom said } && (ReferenceEquals(said, effect) || said.Free == effect.Free && Equals(said.From, effect.From) && ForLands(said) == ForLands(effect))
                && abilities[i + 1] is ActivationLimits { ForCasting: true } limits && limits.Timings.Any(t => t.Kind is nameof(TimingKind.OnceEachTurn)))
                return true;
        return false;
    }

    /// <summary>Whether <paramref name="source"/>'s once-each-turn permission has been used this turn.</summary>
    bool UsedThisTurn(GameObject source, MayPlayFrom effect = null) => source.Chosen(effect is not null && ForLands(effect) ? LandPermissionUsed : PermissionUsed) == State.Turn.ToString();

    /// <summary>"You may play a land and cast a spell from among …": the land and the spell are each once a turn, kept apart.</summary>
    static bool ForLands(MayPlayFrom effect) => effect.Plays.Count > 0 && effect.Plays.All(x => x is { Verb: "Play", What: ObjectSelector { Filter.Kinds: [{ Value: "Land" }] } });

    const string LandPermissionUsed = "LandPermissionUsedTurn";

    /// <summary>The permanent whose standing offer lets <paramref name="obj"/>, in <paramref name="player"/>'s hand, be cast without paying its mana cost now; null when none does.</summary>
    GameObject FreeFromHand(GameObject obj, PlayerId player)
    {
        if (obj.Zone != Zone.Hand || obj.Card.IsLand || State.ActivePlayer != player)
            return null;
        foreach (var (effect, _, source) in Characteristics.StaticEffects(State))
            if (effect is MayPlayFrom offer && source.Controller == player && FreeOffer(offer)
                && (offer.From is not null || offer.Among is Union union && union.Members.Any(FromHand))
                && offer.Plays.Any(x => PlayableBy(x, obj, player, source.Id)) && !(OnceEachTurn(source, offer) && UsedThisTurn(source)))
                return source;
        return null;
    }

    /// <summary>The permanents to mark as used when <paramref name="cast"/> is taken: those whose once-each-turn permission or cost the cast is under.</summary>
    IEnumerable<ObjectId> OncePermissionsOf(CastSpell cast, PlayerId player)
    {
        if (FaceOf(cast) is not { } obj)
            yield break;
        // "Once each turn, you may pay {0} rather than pay the mana cost for a spell you cast …": the permanent whose alternative it is.
        if (cast.Alternative % BackAlternative >= 1000
            && GrantedAlternativesWithHolders(obj, player).FirstOrDefault(x => x.Index == cast.Alternative % BackAlternative) is { Once: true, Holder: { } holder })
            yield return holder.Id;
        if (obj.Zone == Zone.Hand)
        {
            if (cast.Alternative is -1 or BackFaceCast && cast.Free && !FreeCastGranted(obj, player) && FreeFromHand(obj, player) is { } source && Characteristics.StaticEffects(State).Any(x => x.Source.Id == source.Id && x.Effect is MayPlayFrom offer && FreeOffer(offer) && OnceEachTurn(source, offer)))
                yield return source.Id;
        }
        else if (ByPermission(cast) && PermissionsOf(cast, player).FirstOrDefault()?.Once is { } once)
            yield return once;
    }

    /// <summary>"You may cast this card from your graveyard using its warp ability": the keyword whose cost the card may be cast for from there; null for any other permission.</summary>
    public static string GraveyardKeyword(MayPlayFrom from) =>
        from is { Player: PlayerSelector { Kind: PlayerKind.You }, Free: false, Duration: null, From.Zone: nameof(Zone.Graveyard), Plays.Count: > 0, Using: KeywordCost { Keyword.Keyword: var keyword } }
        && from.Plays.All(x => x.What is Self) && _keywordCasts.Any(x => x.Keyword == keyword) ? keyword : null;

    /// <summary>"You may cast creature spells from your graveyard using their sneak abilities": read where sneak is offered (Game.SneakActions).</summary>
    public static bool SneakFromGraveyard(MayPlayFrom from) =>
        from is { Player: PlayerSelector { Kind: PlayerKind.You }, Free: false, Duration: null, From.Zone: nameof(Zone.Graveyard), From.Owner: null or PlayerSelector { Kind: PlayerKind.You }, Plays.Count: > 0, Using: KeywordCost { Keyword.Keyword: "Sneak" } }
        && from.Plays.All(x => x.Verb == "Cast" && x.What is ObjectSelector);

    /// <summary>Whether <paramref name="keyword"/> is a cost a card may be cast for from its graveyard when it says so ("using its blitz ability").</summary>
    public static bool CastFromGraveyardFor(string keyword) => _keywordCasts.Any(x => x.Keyword == keyword);

    /// <summary>The ways <paramref name="obj"/>, in its owner's graveyard, could be cast for a keyword's cost its own ability lets it be cast for from there.</summary>
    IEnumerable<LegalAction> GraveyardKeywordActions(GameObject obj, PlayerId player, bool sorcerySpeed)
    {
        if (!AsInGraveyardOf(player, obj) || Forbidden(player, obj) || Characteristics.Of(State, obj).LostAbilities || !(sorcerySpeed || obj.Card.Keywords.Contains("Flash")) || !TargetsAvailable(SpellSlots(obj.Card), player, obj.Id))
            yield break;
        foreach (var keyword in obj.Card.Abilities.OfType<StaticAbility>().Select(x => x.Effect is MayPlayFrom own ? GraveyardKeyword(own) : null).Where(x => x is not null).Distinct().ToList())
            foreach (var cast in KeywordCastActions(obj, player).OfType<CastSpell>())
                if (_keywordCasts.Any(x => x.Keyword == keyword && x.Index == cast.Alternative))
                    yield return cast;
    }

    public static bool PlayFromHandled(MayPlayFrom from) =>
        FreeOnYourTurn(from) || GraveyardKeyword(from) is not null || FreeFromExiledWithThis(from) ||
        from is { Player: PlayerSelector { Kind: PlayerKind.You }, Free: false, Plays.Count: > 0 }
        && from.Duration is null or While or DuringPhase { Phase: { Phase: "Turn", Whose: PlayerSelector { Kind: PlayerKind.You } } }
        && (from.Using is null || LifeForMana(from.Using) || from.Using is PayMana && from.Plays.All(x => x.What is Self)
            || ManaAndMore(from.Using).Mana is not null && from.From?.Zone is nameof(Zone.Graveyard) && from.Plays.All(x => x.What is Self)
            || AdditionalFor(from.Using) is not null && from.From?.Zone is nameof(Zone.Graveyard) or nameof(Zone.Library) && from.Plays.All(x => x.What is ObjectSelector or Self)
            // "From among cards you own exiled with this creature by removing three counters … in addition to paying their other costs".
            || AdditionalFor(from.Using) is not null && from.From is null && ExiledWithThis(from.Among) && from.Plays.All(x => x.What is ObjectSelector))
        && (from.From is { Zone: nameof(Zone.Library), Position: "Top" } && from.Plays.All(x => x.What is ObjectSelector)
            || from.From?.Zone is nameof(Zone.Graveyard) or nameof(Zone.Exile) && from.Plays.All(x => x.What is Self or ObjectSelector)
            // "You may play lands and cast spells from among cards exiled with this creature."
            || from.From is null && ExiledWithThis(from.Among) && from.Plays.All(x => x.What is ObjectSelector))
        // "Each player may play lands and cast spells from among cards they exiled with this artifact this turn" (EachTheirOwn).
        // "During each player's turn, that player may cast a spell from among …" (PermissionTimely: the one whose turn it is).
        || from is { Player: PlayerSelector { Kind: PlayerKind.EachPlayer }, Free: false, Duration: null or DuringPhase { Phase: { Phase: "Turn", Whose: PlayerSelector { Kind: PlayerKind.ThatPlayer } } }, Using: null, From: null, Plays.Count: > 0 }
            && ExiledWithThis(from.Among) && from.Plays.All(x => x.What is ObjectSelector);

    /// <summary>
    /// Whether an effect's "you may play …" is one the engine grants as it resolves (Game.GrantPlay): yours, for the cards
    /// the effect names ("those cards", "that card"), for a time the engine keeps ("this turn", "until your next turn",
    /// "for as long as it remains exiled").
    /// </summary>
    public static bool PlayFromGranted(MayPlayFrom from) =>
        // "… from other players' graveyards this turn as though those cards were in your graveyard" (Shaman's Trance, TheirGraveyards).
        from is { AsThoughYours: true, Player: PlayerSelector { Kind: PlayerKind.You }, Duration: ThisTurn, From.Zone: nameof(Zone.Graveyard), Using: null, Free: false } ||
        // "You may play lands and cast spells from that player's hand this turn" (Sen Triplets): the cards there as the effect resolves.
        from is { Player: PlayerSelector { Kind: PlayerKind.You }, Free: false, Using: null, Duration: ThisTurn, From.Zone: nameof(Zone.Hand) or nameof(Zone.Graveyard),
            Among: ObjectSelector { Quantifier: Quantifier.All, Filter.Zone: { Zone: nameof(Zone.Hand) or nameof(Zone.Graveyard), Owner: Reference or PlayerSelector { Kind: not PlayerKind.You } } amongZone }, Plays.Count: > 0 }
            && amongZone.Zone == from.From.Zone && from.Plays.All(x => x.What is ObjectSelector) ||
        from is { Player: null or PlayerSelector { Kind: PlayerKind.You }, Plays.Count: > 0 } && (from.Using is null || LifeForMana(from.Using))
        // "Without paying their mana costs" with no end stated is an offer to play/cast now (Gix, Yawgmoth Praetor).
        // (Or "from one of those piles", Brilliant Ultimatum.)
        && (!(from.Free && from.Duration is null) || from.Among is Reference or ObjectSelector { Quantifier: Quantifier.Those } or ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.Pile) }] } && from.Plays.All(x => x.What is ObjectSelector))
        && (from.Among is Self or Reference or ObjectSelector { Quantifier: Quantifier.Those } or ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.Pile) }] }
            ? from.Plays.All(x => x.What is Self or Reference or ObjectSelector)
            : from.Among is null && (from.Plays.All(x => x.What is Reference) || from.From?.Zone == "OutsideTheGame" && from.Plays.All(x => x.What is ObjectSelector)))
        && from.From?.Zone is null or nameof(Zone.Exile) or nameof(Zone.Graveyard) or "OutsideTheGame"
        && from.Duration is null or ThisTurn or While { Condition: IsInZone } or UntilPhase { Phase.Phase: "EndOfTurn" } or UntilPhase { Phase: { Phase: "Turn", Next: true } }
            or UntilPhase { Phase: { Phase: "Turn", Part: "End", Whose: PlayerSelector { Kind: PlayerKind.You } } };

    /// <summary>
    /// "Once during each of your turns, you may play a land or cast a spell from among the cards exiled with this permanent
    /// without paying its mana cost": a standing free play of the cards the permanent exiled (Game.StaticPermitted), on your
    /// turn or always; once each turn when its limit follows it.
    /// </summary>
    static bool FreeFromExiledWithThis(MayPlayFrom from) =>
        from is { Player: PlayerSelector { Kind: PlayerKind.You }, Free: true, Using: null, From: null, Plays.Count: > 0 }
        && from.Duration is null or DuringPhase { Phase: { Phase: "Turn", Whose: PlayerSelector { Kind: PlayerKind.You } } }
        && ExiledWithThis(from.Among) && from.Plays.All(x => x.What is ObjectSelector);

    /// <summary>Whether a selector means the cards exiled with the permanent itself.</summary>
    /// <summary>"Each player may play … cards they exiled with this artifact": a permission for every player, to the cards they exiled (their own, where who exiled them isn't recorded).</summary>
    static bool EachTheirOwn(MayPlayFrom among) => among.Player is PlayerSelector { Kind: PlayerKind.EachPlayer };

    public static bool ExiledWithThis(Selector among) =>
        among is ObjectSelector { Filter.With: { } with } && with.Any(x => x is Related { Relation: Relation.ExiledWith, To: Self });

    /// <summary>
    /// "As long as …, you may cast the exiled card, and mana of any type can be spent to cast that spell" (Null Summoner):
    /// a static permission to cast cards exiled with this permanent, optionally spending mana of any color/type.
    /// </summary>
    public static (PlayCard Play, bool AnyMana)? ExiledPlayPermission(Effect effect) =>
        (effect is Optional { Effect: var inner } ? inner : effect) switch
        {
            PlayCard { Player: null or PlayerSelector { Kind: PlayerKind.You }, From: null, Duration: null, ByPaying: null, Card: var card } play when ExiledWithThis(card) => (play, false),
            Sequence { Steps: [PlayCard { Player: null or PlayerSelector { Kind: PlayerKind.You }, From: null, Duration: null, ByPaying: null, Card: var card } play, SpendManaAsThough { AsThough: "AnyColor" or "Type" or "AnyType" }] } when ExiledWithThis(card) => (play, true),
            _ => null,
        };

    /// <summary>Whether a static permission's duration allows <paramref name="player"/> now: "during each of your turns" only on their turn.</summary>
    bool PermissionTimely(MayPlayFrom from, PlayerId player) =>
        from.Duration is not DuringPhase { Phase.Whose: PlayerSelector { Kind: PlayerKind.You or PlayerKind.ThatPlayer } } || State.ActivePlayer == player;

    /// <summary>The permission <paramref name="player"/> would cast or play <paramref name="card"/> under now, if any.</summary>
    PlayPermission PermissionFor(ObjectId card, PlayerId player) =>
        Permitted(player).Concat(StaticPermitted(player)).FirstOrDefault(x => x.Card.Id == card).Permission;

    /// <summary>"You may spend mana as though it were mana of any type to cast that spell": the permissions just given for <paramref name="cards"/> take any mana.</summary>
    public void AllowAnyMana(IEnumerable<ObjectId> cards, PlayerId player, bool colorless = false)
    {
        foreach (var card in cards)
            if (State.PermissionList.Any(x => x.Card == card && x.Player == player))
                Emit(new AnyManaAllowed(card, player, colorless));
    }

    /// <summary>Whether a play permission's verb and selector allow <paramref name="player"/> playing <paramref name="card"/>: "play" lands or spells, "cast" spells only.</summary>
    public bool PlayableBy(Playable play, GameObject card, PlayerId player, ObjectId source)
    {
        // As its back face, where that is asked: a room's second door, an adventure; not of a card that speaks of itself.
        if (_permittingBacks)
        {
            if (play.What is Self || !HasBackToPlay(card))
                return false;
            card = AsBackFace(card);
        }
        // Cast face down, where that is asked: the nameless 2/2 it is as a spell.
        if (_permittingFaceDown)
        {
            if (!CanBeFaceDown(card.Card))
                return false;
            card = card with { Card = FaceDownCard(card.Card) };
        }
        if (play.Verb == "Cast" && card.Card.IsLand)
            return false;
        if (play.What is Self)
            return card.Id == source;
        // As it would be played: a card exiled face down is played face up.
        var asPlayed = card with { Zone = card.Card.IsLand ? Zone.Battlefield : Zone.Stack, Controller = player, FaceDown = false };
        if (play.What is not ObjectSelector { Filter: var filter })
            return false;
        if (filter is null)
            return true;
        var clean = filter with { Zone = null };
        return Filters.Matches(State, clean, asPlayed, player, source)
            || (clean.Kinds?.Any(k => k.Value == nameof(ObjectKind.Card)) ?? false) && Filters.Matches(State, clean, card, player, source);
    }

    /// <summary>The cards static abilities let <paramref name="player"/> play from elsewhere now: from the top of their library, or a card's own from its graveyard or exile.</summary>
    IEnumerable<(PlayPermission Permission, GameObject Card)> StaticPermitted(PlayerId player)
    {
        var you = State.Player(player);
        foreach (var open in State.LifeGainBanList.Where(x => x.Action == KeepingTheirHandFrom(player)))
            foreach (var card in open.Players.SelectMany(x => State.InZone(Zone.Hand, x)).ToList())
                yield return (new PlayPermission(card.Id, player, card.ZoneChangeCount, open.ExpiresAfterTurn, false), card);
        if (you.Library.Count > 0 && State.Object(you.Library[0]) is { } top)
            foreach (var (effect, _, source) in Characteristics.StaticEffects(State))
                if (effect is MayPlayFrom { From.Zone: nameof(Zone.Library) } fromTop && fromTop.From.Owner is null or PlayerSelector { Kind: PlayerKind.You } && source.Controller == player && PlayFromHandled(fromTop) && XsPermitted(fromTop.Plays, top, player, source.Id, LifeForMana(fromTop.Using)) is { } xs)
                {
                    // "Once each turn, you may cast an instant or sorcery spell from the top of your library": not again this turn.
                    var once = OnceEachTurn(source, fromTop);
                    if (once && UsedThisTurn(source))
                        continue;
                    yield return (new PlayPermission(top.Id, player, top.ZoneChangeCount, null, false, ForLife: LifeForMana(fromTop.Using), Extra: AdditionalFor(fromTop.Using), Once: once ? source.Id : null, Rider: HeldRider(source)) { MostX = xs.Most, LeastX = xs.Least }, top);
                    break;
                }
        // "You may play the top card of their library" (Xanathar): an opponent's library, its top card (two players, so the one opponent).
        foreach (var (effect, _, source) in Characteristics.StaticEffects(State))
            if (effect is MayPlayFrom { From: { Zone: nameof(Zone.Library), Position: "Top", Owner: PlayerSelector { Kind: PlayerKind.AnyOpponent or PlayerKind.EachOpponent } } } theirTop
                && source.Controller == player && PlayFromHandled(theirTop)
                && State.Players.FirstOrDefault(x => x.Id != player) is { Library.Count: > 0 } opponent && State.Object(opponent.Library[0]) is { } theirs
                && theirTop.Plays.Any(x => PlayableBy(x, theirs, player, source.Id)))
            {
                yield return (new PlayPermission(theirs.Id, player, theirs.ZoneChangeCount, null, false, Source: source.Id), theirs);
                break;
            }
        // "Once during each of your turns, you may cast a spell from your hand or the top of your library without paying its mana cost."
        if (you.Library.Count > 0 && State.ActivePlayer == player && State.Object(you.Library[0]) is { Card.IsLand: false } freeTop)
            foreach (var (effect, _, source) in Characteristics.StaticEffects(State))
                if (effect is MayPlayFrom { From: null, Among: Union offered } offer && source.Controller == player && FreeOffer(offer) && offered.Members.Any(FromLibraryTop)
                    && offer.Plays.Any(x => PlayableBy(x, freeTop, player, source.Id)))
                {
                    var once = OnceEachTurn(source, offer);
                    if (once && UsedThisTurn(source))
                        continue;
                    yield return (new PlayPermission(freeTop.Id, player, freeTop.ZoneChangeCount, null, true, Once: once ? source.Id : null), freeTop);
                    break;
                }

        // "You may play lands from your graveyard", "you may cast spells from among cards exiled with this creature": a
        // permanent's permission for the cards its filter names, in your graveyard or in exile.
        foreach (var (effect, _, source) in Characteristics.StaticEffects(State))
            if (effect is MayPlayFrom { From.Zone: nameof(Zone.Graveyard) or nameof(Zone.Exile) } elsewhere && source.Controller == player && PlayFromHandled(elsewhere) && PermissionTimely(elsewhere, player) && elsewhere.Plays.All(x => x.What is ObjectSelector))
            {
                // "Once during each of your turns, you may cast …": not again this turn.
                var once = OnceEachTurn(source, elsewhere);
                if (once && UsedThisTurn(source, elsewhere))
                    continue;
                var zone = elsewhere.From.Zone == nameof(Zone.Graveyard) ? Zone.Graveyard : Zone.Exile;
                var yours = zone == Zone.Graveyard && elsewhere.From.Owner is null or PlayerSelector { Kind: PlayerKind.You };
                // "From the top of your graveyard": only the card on top.
                var onTop = zone == Zone.Graveyard && elsewhere.From.Position == "Top" ? State.Player(player).Graveyard.LastOrDefault() : (ObjectId?)null;
                foreach (var card in State.All.Where(x => x.Zone == zone && !x.FaceDown && (!yours || AsInGraveyardOf(player, x)) && (onTop is null && elsewhere.From.Position != "Top" || x.Id == onTop)).ToList())
                    // "A permanent spell of each permanent type": one spell cast as each type a turn (Muldrotha).
                    // ("From among cards you own in exile with croak counters on them": only those of the cards there, Grolnok.)
                    if (XsPermitted(elsewhere.Plays, card, player, source.Id, LifeForMana(elsewhere.Using)) is { } xs
                        && (elsewhere.Among is not ObjectSelector { Filter: { } named } || Filters.Matches(State, named, card, player, source.Id))
                        && (elsewhere.OnePerPermanentType != true || TypesLeft(State, source.Id, player, card, permanents: true).Count > 0))
                        yield return (new PlayPermission(card.Id, player, card.ZoneChangeCount, null, false, ForLife: LifeForMana(elsewhere.Using), Extra: AdditionalFor(elsewhere.Using), Once: once ? source.Id : null, Rider: HeldRider(source)) { OnceForLands = ForLands(elsewhere), PerPermanentTypeOf = elsewhere.OnePerPermanentType == true ? source.Id : null, MostX = xs.Most, LeastX = xs.Least }, card);
            }
            else if (effect is MayPlayFrom { From: null } among && (source.Controller == player || EachTheirOwn(among)) && ExiledWithThis(among.Among) && PlayFromHandled(among) && PermissionTimely(among, player))
            {
                // "Each player may play lands and cast spells from among cards they exiled with this artifact this turn": a player's own,
                // exiled this turn.
                // (On each player's turn that player's, whoever exiled them; "the cards they don't own exiled with it": others' only.)
                var theirOwn = EachTheirOwn(among) && among.Duration is null;
                var others = among.Among is ObjectSelector { Filter.Qualifiers: { } owned } && owned.Any(x => x.Quality == "OwnedByOthers");
                var thisTurn = among.Among is ObjectSelector { Filter.Qualifiers: { } marks } && marks.Any(x => x.Quality == "ExiledThisTurn");
                // "From among cards you own exiled with this creature" (Dawnhand Dissident).
                var own = among.Among is ObjectSelector { Filter.Controller: { Relation: "Own", Negated: false, Player: PlayerSelector { Kind: PlayerKind.You } } };
                // "Once during each of your turns, you may play a land or cast a spell from among the cards exiled with this
                // permanent without paying its mana cost": not again this turn.
                var once = OnceEachTurn(source, among);
                if (once && UsedThisTurn(source))
                    continue;
                // The cards this permanent exiled, still in exile, face down too ("exile the top card of that player's library face
                // down … you may play cards exiled with this class"); "… pay life equal to its mana value rather than pay its mana cost".
                foreach (var link in ExileLinks.Of(State, source.Id).ToList())
                    if (State.Object(link.Card) is { Zone: Zone.Exile } card && card.ZoneChangeCount == link.CardZoneChanges && XsPermitted(among.Plays, card, player, source.Id, among.Free || LifeForMana(among.Using)) is { } xs
                        && (!theirOwn || (link.By ?? card.Owner) == player) && (!others || card.Owner != player) && (!own || card.Owner == player) && (!thisTurn || State.ThisTurnEventList.OfType<ZoneMoved>().Any(x => x.Object == link.Card && x.To == Zone.Exile)))
                        yield return (new PlayPermission(card.Id, player, card.ZoneChangeCount, null, among.Free, ForLife: LifeForMana(among.Using), Extra: AdditionalFor(among.Using), Once: once ? source.Id : null, Rider: HeldRider(source)) { MostX = xs.Most, LeastX = xs.Least }, card);
            }
            else if (ExiledPlayPermission(effect) is var (playExiled, anyMana) && source.Controller == player)
            {
                foreach (var link in ExileLinks.Of(State, source.Id).ToList())
                    if (State.Object(link.Card) is { Zone: Zone.Exile } card && card.ZoneChangeCount == link.CardZoneChanges && !card.Card.IsLand)
                        yield return (new PlayPermission(card.Id, player, card.ZoneChangeCount, null, playExiled.Free, AnyMana: anyMana), card);
            }

        foreach (var obj in State.All.Where(x => (x.Owner == player && x.Zone is Zone.Graveyard or Zone.Exile || AsInGraveyardOf(player, x)) && !x.FaceDown).ToList())
            // (Granted ones as their card would have them: Kethis, the Hidden Hand's "each legendary card in your graveyard gains
            // 'you may play this card from your graveyard'" is held as said, and Mox Amber in the graveyard wasn't offered.)
            foreach (var ability in obj.Card.Abilities.Concat(State.Temporary.Where(x => x.Target == obj.Id && x.ActiveIn(State)).SelectMany(x => x.Abilities ?? []).Select(CardDefinition.AsGranted)).OfType<StaticAbility>())
            {
                if (ability.Effect is not MayPlayFrom own || !PlayFromHandled(own) || own.Using is KeywordCost || own.From?.Zone != obj.Zone.ToString() || !own.Plays.All(x => x.What is Self) || !own.Plays.Any(x => PlayableBy(x, obj, player, obj.Id)))
                    continue;
                if (ability.While is { } condition && Conditions.Evaluate(condition, new EffectContext(this, player, obj.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))) != true)
                    continue;
                if (!PermissionTimely(own, player))
                    continue;
                // "You may cast this card from your graveyard by paying {w}{u}{b}{r}{g} rather than paying its mana cost."
                var (withMore, more) = ManaAndMore(own.Using);
                var cost = (own.Using as PayMana ?? withMore) is { } paying ? ManaCost.Parse(string.Concat(paying.Symbols)) : null;
                // "You may cast this card from your graveyard by discarding a card in addition to paying its other costs."
                // "If you cast this card this way and it would be put into your graveyard, exile it instead": the card's own rider.
                var rider = obj.Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<Replacement>().Select(ReplacementRiders.SpellRiderOf).FirstOrDefault(x => x is not null)
                    ?? obj.Card.Abilities.OfType<RiddenAbility>().Select(x => x.Rider).FirstOrDefault();
                yield return (new PlayPermission(obj.Id, player, obj.ZoneChangeCount, null, false, Cost: cost, Extra: more ?? AdditionalFor(own.Using), Rider: rider), obj);
                break;
            }
    }

    /// <summary>Whether an activation or casting timing restriction allows acting now: "activate only if …", "only during your turn", "only during combat".</summary>
    bool TimingAllows(Timing timing, GameObject obj, PlayerId player)
    {
        switch (timing.Kind)
        {
            case nameof(TimingKind.SorcerySpeed) or nameof(TimingKind.InstantSpeed) or nameof(TimingKind.OnceEachTurn) or nameof(TimingKind.Once) or "AnyPlayer" or OnlyWhileOnStack or OpponentsOnly or EnchantedControllerOnly or OwnerOnly or GiverOnly or "TimesEachTurn" or nameof(TimingKind.DoneOnceEachTurn) or "Exhaust" or "PowerUp" or "XCantBeZero" or "Convoke":
                return true;
            case "If":
                return Conditions.Evaluate(timing.If, new EffectContext(this, player, obj.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))) == true;
            // A boast ability: only if this creature attacked this turn.
            case "Boast":
                return State.AttackedThisTurn?.Contains(obj.Id) == true;
            case "During" when timing.Phase is { } phase:
            {
                // "Cast this spell only during the declare blockers step": the lowering reads "the" as "that player's", but a combat step
                // is the active player's whoever acts in it (Fog Patch is cast on the opponent's turn); "only during their turn" is the
                // acting player's.
                if (phase.Whose is { } whose && !(whose is PlayerSelector { Kind: PlayerKind.ThatPlayer }
                    && phase.Phase is "DeclareAttackersStep" or "DeclareBlockersStep" or "CombatDamageStep" or "EndOfCombatStep" or "BeginningOfCombatStep"))
                {
                    var ctx = new EffectContext(this, player, obj.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
                    var players = whose is PlayerSelector { Kind: PlayerKind.ThatPlayer } ? [player] : Resolver.Players(whose, ctx);
                    if (!players.Contains(State.ActivePlayer))
                        return false;
                }
                return DuringPhase(phase.Phase);
            }
            // "Cast this spell only before the combat damage step", "only before attackers are declared": earlier in the turn than that step.
            case "Before" when timing.Phase is { } point:
                return (point.Phase is "Combat" or "CombatPhase" ? Step.BeginCombat : Conditions.StepOf(point.Phase.EndsWith("Step", StringComparison.Ordinal) && Conditions.StepOf(point.Phase) is null ? point.Phase[..^4] : point.Phase)) is { } before && State.Step < before
                    // (In a second combat of the turn attackers have been declared already; "only during combat before blockers are declared" is said of each combat.)
                    && (!BegunThisTurn(before) || obj.Card.Abilities.OfType<ActivationLimits>().Any(x => x.Timings.Contains(timing) && x.Timings.Any(t => t is { Kind: "During", Phase.Phase: "Combat" or "CombatPhase" })));
            // "Cast this spell only after combat": later in the turn than combat.
            // (The declaring opens its step, so "only after blockers are declared" allows the rest of that step too: Aleatory.)
            case "After" when timing.Phase is { Phase: "DeclareBlockers" or "DeclareAttackers" } declared:
                return Conditions.StepOf(declared.Phase) is { } done && State.Step >= done;
            case "After" when timing.Phase is { } point:
                return (point.Phase is "Combat" or "CombatPhase" ? Step.EndCombat : Conditions.StepOf(point.Phase.EndsWith("Step", StringComparison.Ordinal) && Conditions.StepOf(point.Phase) is null ? point.Phase[..^4] : point.Phase)) is { } after && State.Step > after;
            default:
                return false;
        }
    }

    /// <summary>Whether this step has begun already in the turn, in this combat or an earlier one.</summary>
    bool BegunThisTurn(Step step)
    {
        var all = State.GameEventList;
        for (var i = all.Count - 1; i >= 0 && all[i] is not TurnBegan; i--)
            if (all[i] is StepBegan began && began.Step == step)
                return true;
        return false;
    }

    /// <summary>Whether the game is in the named phase or step now ("Turn" is always).</summary>
    public bool DuringPhase(string phase) =>
        phase switch
        {
            null or "Turn" => true,
            "CombatPhase" or "Combat" => State.Step is Step.BeginCombat or Step.DeclareAttackers or Step.DeclareBlockers or Step.CombatDamage or Step.EndCombat,
            "DeclareBlockersStep" => State.Step == Step.DeclareBlockers,
            "DeclareAttackersStep" => State.Step == Step.DeclareAttackers,
            "MainPhase" => State.IsMainPhase,
            _ => Conditions.StepOf(phase) is { } step && State.Step == step,
        };

    public static readonly ImmutableHashSet<string> TimingKinds =
        [nameof(TimingKind.SorcerySpeed), OnlyWhileOnStack, nameof(TimingKind.InstantSpeed), nameof(TimingKind.OnceEachTurn), nameof(TimingKind.Once), "If", "During", "Before", "After", "AnyPlayer", OpponentsOnly, EnchantedControllerOnly, OwnerOnly, GiverOnly, "TimesEachTurn", nameof(TimingKind.DoneOnceEachTurn), "XCantBeZero", "Convoke"];

    /// <summary>
    /// The fewest creatures that can block <paramref name="attacker"/>, fewer being no block at all: two for menace, N for
    /// "can't be blocked except by N or more creatures", all the defender's for "unless all creatures defending player controls
    /// block it". For the bots' blocks and the blockers prompt, which otherwise offer a lone blocker that's then dropped.
    /// </summary>
    public static int FewestBlockers(GameState state, GameObject attacker)
    {
        var traits = Characteristics.Of(state, attacker);
        var least = traits.HasKeyword("Menace") ? 2 : 1;
        foreach (var rule in traits.Rules.Where(r => r.Cant == "BeBlocked" && !r.LimitsWhich))
        {
            var ctx = EffectContext.Snapshot(state, rule.Controller, rule.Source);
            if (rule.If is not null && Conditions.Evaluate(rule.If, ctx) != true)
                continue;
            least = Math.Max(least, rule.By is ObjectSelector { Count: CountOf all } ? Quantities.Evaluate(all, ctx) ?? 0 : rule.BlockerCount.Min);
        }
        return least;
    }

    /// <summary>Whether a combat rule applies now: its condition holds (judged from its source).</summary>
    /// <summary>
    /// Whether a combat rule's condition holds: on the game as it is or on a provisional state (<paramref name="among"/>, the
    /// attackers as declared), about the creature the rule is judged for ("creatures that attacked during their controller's
    /// last turn can't attack": "it" is that creature).
    /// </summary>
    bool RuleHolds(CombatRule rule, ObjectId? about = null, GameState among = null) => RuleHolds(among is null ? this : null, among ?? State, rule, about);

    static bool RuleHolds(Game game, GameState state, CombatRule rule, ObjectId? about)
    {
        if (rule.If is null)
            return true;
        var ctx = game is not null
            ? new EffectContext(game, rule.Controller, rule.Source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))
            : EffectContext.Snapshot(state, rule.Controller, rule.Source);
        if (about is { } creature)
            ctx = ctx with { Subject = TargetRef.Of(creature), Last = [TargetRef.Of(creature)] };
        return Conditions.Evaluate(rule.If, ctx) == true;
    }

    /// <summary>Whether <paramref name="other"/> is one of the creatures a rule's "by" names (for "can't be blocked by walls", "can't block creatures with power 2 or greater", "can't block it").</summary>
    /// <param name="about">The creature the rule is on, which "creatures with greater power" are compared with: "whenever a creature
    /// you control with reach attacks, … it can't be blocked by creatures with greater power" (Tadeas) had compared them with Tadeas.</param>
    static bool RuleNames(GameState state, CombatRule rule, GameObject other, ObjectId? about = null) =>
        rule.By switch
        {
            Self => other.Id == rule.Source,
            ObjectSelector selector => Filters.Matches(state, selector.Filter, other, rule.Controller, rule.Source, selector.Other ? rule.Source : null,
                ctx: about is { } named && selector.Filter?.With?.OfType<CharacteristicCompared>().Select(x => (x.Other as Reference)?.Binding).FirstOrDefault(x => x is not null) is { } binding
                    // "Can't block creatures with power equal to or greater than the enchanted creature's toughness" (Ironclaw Curse): the creature the rule is on.
                    ? EffectContext.Snapshot(state, rule.Controller, rule.Source) with { Bindings = new() { [binding] = [TargetRef.Of(named)] } }
                    : about is { } compared && selector.Filter?.With?.Any(x => x is RelativeCharacteristic) == true ? EffectContext.Snapshot(state, rule.Controller, rule.Source) with { TriggerSubject = TargetRef.Of(compared) } : null),
            // "Can't be blocked by vampires or zombies", "except by walls and/or creatures with flying".
            Union union => union.Members.Any(member => RuleNames(state, rule with { By = member }, other, about)),
            // "Creatures in a pile with the chosen label": those the effect bound, fixed as it resolved.
            PinnedTargets pinned => pinned.Refs.Any(x => x.Object == other.Id),
            _ => false,
        };

    /// <summary>Whether the uncounterable rule protects a spell: "this spell can't be countered" on it, or "creature spells can't be countered" on a permanent.</summary>
    /// <summary>
    /// A rule held for a player for a time: "spells you control can't be countered this turn", "creature spells you cast
    /// this turn can't be countered" — the action is this, then ":" and the card types it covers, if only some.
    /// </summary>
    public const string SpellsUncounterable = "SpellsUncounterable";

    /// <summary>
    /// The held rule for a selector that names its controller's spells, every one or those of some card types ("spells
    /// you control", "other spells you control", "creature spells you cast this turn"), or null for any other selector.
    /// Such a rule reaches the spells cast later too.
    /// </summary>
    public static string UncounterableRule(Selector spells) =>
        spells is ObjectSelector { Quantifier: Quantifier.All, Filter: { Kinds: [{ Value: "Spell" }], With: [CastBy { Player: PlayerSelector { Kind: PlayerKind.You } }], Controller: null, Qualifiers: var qualifiers } }
        && (qualifiers ?? []).All(q => q is { Vocabulary: "CardType", Negated: false })
            ? qualifiers is { Count: > 0 } ? SpellsUncounterable + ":" + string.Join(',', qualifiers.Select(q => q.Quality)) : SpellsUncounterable
            : null;

    /// <summary>What joins a held "can't be countered" rule to the countering it's limited to: "SpellsUncounterable#BeCounteredBy||Spells|Blue".</summary>
    public const char CounteredBySeparator = '#';

    /// <summary>Whether a held "can't be countered" rule covers <paramref name="spell"/> being countered by <paramref name="counterer"/>.</summary>
    bool UncounterableHeld(GameObject spell, GameObject counterer) =>
        State.LifeGainBanList.Any(x => x.Players.Contains(spell.Controller) && x.Action is { } held && held.StartsWith(SpellsUncounterable, StringComparison.Ordinal)
            && HeldCovers(held, spell, counterer));

    bool HeldCovers(string held, GameObject spell, GameObject counterer)
    {
        // "Spells you control can't be countered by blue or black spells this turn": only countering by such spells.
        var at = held.IndexOf(CounteredBySeparator);
        if (at >= 0 && !CounteredByBarred(held[(at + 1)..], spell, counterer))
            return false;
        var rule = at < 0 ? held : held[..at];
        return rule.Length == SpellsUncounterable.Length || rule[(SpellsUncounterable.Length + 1)..].Split(',').Any(Characteristics.Of(State, spell).Types.Contains);
    }

    /// <summary>The restriction word for "can't be countered by blue spells": "BeCounteredBy||Spells|Blue", spelled as "BeTargetedBy|…" is (TargetSlots.Barred).</summary>
    public const string CounteredBy = "BeCounteredBy";

    /// <summary>Whether a "can't be countered by blue spells" restriction speaks of <paramref name="counterer"/>, the spell (or ability's source) doing the countering.</summary>
    bool CounteredByBarred(string restriction, GameObject spell, GameObject counterer) =>
        counterer is not null && restriction.StartsWith(CounteredBy + "|", StringComparison.Ordinal) && TargetSlots.Barred(State, restriction, spell, counterer);

    /// <summary>
    /// Whether a spell plainly can't be countered, as anyone can see from its text and the permanents' ("this spell can't be
    /// countered", Thrun; "creature spells you control can't be countered"): for the bots, who see the state but not the game.
    /// </summary>
    public static bool PlainlyUncounterable(GameState state, GameObject spell)
    {
        static IReadOnlyList<string> OwnRule(Ability ability) =>
            CardDefinition.Unwrap(ability) switch
            {
                SpellAbility { Effect: CantBeTargeted { Objects: Self } rule } => rule.By,
                StaticAbility { Effect: CantBeTargeted { Objects: Self } rule } => rule.By,
                EffectLine { Effect: CantBeTargeted { Objects: Self } rule } => rule.By,
                _ => null,
            };
        if (spell.Card.Abilities.Any(a => OwnRule(a)?.Contains("Countered") == true))
            return true;
        if (Characteristics.Of(state, spell).Cant("BeCountered"))
            return true;
        foreach (var source in state.Battlefield)
            foreach (var ability in Characteristics.AbilitiesOf(state, source).OfType<StaticAbility>())
                if (ability.Effect is CantBeTargeted { Objects: ObjectSelector selector, By: var by } && by?.Contains("Countered") == true
                    && Filters.Matches(state, selector.Filter, spell, source.Controller, source.Id))
                    return true;
        return false;
    }

    /// <summary>Whether the static ability at <paramref name="index"/> follows a mana ability on its line (after any mana restriction): its rider.</summary>
    static bool RidesManaAbility(IReadOnlyList<Ability> abilities, int index)
    {
        for (var j = index - 1; j >= 0; j--)
        {
            if (abilities[j] is StaticAbility { Effect: ManaRestriction })
                continue;
            return CardDefinition.Unwrap(abilities[j]) is ActivatedAbility { Effect: var effect } && IsManaEffect(effect);
        }
        return false;
    }

    /// <summary>Whether a spell on the stack can be countered by what <paramref name="counterer"/> does.</summary>
    internal bool Counterable(ObjectId spell, ObjectId? counterer) =>
        State.Object(spell) is { Zone: Zone.Stack } obj && !CantBeCountered(obj, counterer is { } by ? State.Object(by) : null) && !Characteristics.Of(State, obj).Cant("BeCountered");

    bool CantBeCountered(GameObject spell, GameObject counterer = null)
    {
        static IReadOnlyList<string> OwnRule(Ability ability) =>
            CardDefinition.Unwrap(ability) switch
            {
                SpellAbility { Effect: CantBeTargeted { Objects: Self } rule } => rule.By,
                StaticAbility { Effect: CantBeTargeted { Objects: Self } rule } => rule.By,
                EffectLine { Effect: CantBeTargeted { Objects: Self } rule } => rule.By,
                _ => null,
            };
        if (spell.Card.Abilities.Any(a => OwnRule(a)?.Contains("Countered") == true))
            return true;
        if (OwnRuleUnderCondition(spell, x => x is CantBeTargeted { Objects: Self, By: { } by } && by.Contains("Countered")))
            return true;
        if (UncounterableHeld(spell, counterer) || PromisedTo(spell, NextSpellCantBeCountered).Any())
            return true;
        if (Characteristics.Of(State, spell).Restrictions.Any(x => CounteredByBarred(x, spell, counterer)))
            return true;
        foreach (var source in State.Battlefield)
        {
            var abilities = Characteristics.AbilitiesOf(State, source);
            for (var i = 0; i < abilities.Count; i++)
                // ("Spells you cast with mana value 5 or greater cost {1} less to cast and can't be countered", Thryx: one thing of two.)
                if (abilities[i] is StaticAbility { Effect: var said } && (said is Sequence { Steps: var both } ? both.OfType<CantBeTargeted>().FirstOrDefault() : said) is CantBeTargeted { Objects: { } named, By: var by }
                    && by?.Contains("Countered") == true
                    // Not a mana ability's rider (Cavern of Souls' "spend this mana only to cast a creature spell of the chosen type,
                    // and that spell can't be countered"): that's for the spell its mana paid for (SpentFrom), not every such
                    // spell (an Oblivion Sower cast with Eldrazi Temples was uncounterable).
                    && !RidesManaAbility(abilities, i)
                    // ("Spells and abilities can't be countered", Spider-Punk: either of them.)
                    && (named is Union { Members: var members } ? members : [named]).OfType<ObjectSelector>().Any(x => Filters.Matches(State, x.Filter, spell, source.Controller, source.Id)))
                    return true;
        }
        return false;
    }

    /// <summary>Whether a standing rule keeps an activated or triggered ability on the stack from being countered: "spells and abilities can't be countered" (Spider-Punk).</summary>
    bool CantBeCountered(StackItem ability) =>
        Characteristics.ActiveStatics(State).Any(x => x.Effect is CantBeTargeted { Objects: { } named, By: { } by } && by.Contains("Countered")
            && (named is Union { Members: var members } ? members : [named]).OfType<ObjectSelector>()
                .Any(said => StackAbilities(said.Filter, EffectContext.Snapshot(State, x.Source.Controller, x.Source.Id)).Contains(ability)));

    /// <summary>
    /// A rule a spell's own text gives it under a condition ("if X is 5 or more, this spell can't be countered and the
    /// damage can't be prevented"), judged while the spell is on the stack: the condition is asked as the spell would ask it.
    /// </summary>
    bool OwnRuleUnderCondition(GameObject spell, Func<Effect, bool> rule)
    {
        if (State.Stack.LastOrDefault(x => x.Kind == StackKind.Spell && x.Spell == spell.Id) is not { } item)
            return false;
        foreach (var ability in spell.Card.Abilities)
            if (CardDefinition.Unwrap(ability) is SpellAbility { Effect: Conditional { Else: null } conditional }
                && (conditional.Then is Sequence sequence ? sequence.Steps : [conditional.Then]).Any(rule)
                && Conditions.Evaluate(conditional.If, EffectContext.For(this, item)) == true)
                return true;
        return false;
    }
}

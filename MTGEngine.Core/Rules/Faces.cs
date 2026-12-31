namespace MTGEngine.Core;

/// <summary>
/// Casting a two-faced card's other face: a modal card's back face (or its back-face land played), a split card's second
/// half (both halves at once with fuse; the second only from the graveyard with aftermath, exiled after), an adventure or
/// omen spell half, after which the card goes on an adventure in exile (where its permanent half may be cast) or is
/// shuffled into its owner's library. A transforming card's back face is never cast; see <see cref="Transform"/>.
/// </summary>
public sealed partial class Game
{
    /// <summary>The alternative index that marks casting a card as its back face.</summary>
    public const int BackFaceCast = -26;

    /// <summary>The alternative index that marks casting both halves of a split card with fuse.</summary>
    public const int FusedCast = -27;

    /// <summary>The choice recorded on a card exiled as its adventure resolved, while its permanent half may be cast from exile.</summary>
    public const string OnAnAdventure = "OnAnAdventure";

    /// <summary>
    /// Cast as the back face for an alternative cost (Leyline of Mutation's {w}{u}{b}{r}{g} for the second door of a Room):
    /// this and the alternative's index, as <see cref="CastSpell.Alternative"/>.
    /// </summary>
    public const int BackAlternative = 1_000_000;

    /// <summary>Whether a cast with this <see cref="CastSpell.Alternative"/> is of the card's back face (its second half or door).</summary>
    public static bool CastsBack(int alternative) => alternative is BackFaceCast or >= BackAlternative;

    /// <summary>The card a cast is of, as the face it's cast as; null when it's gone.</summary>
    GameObject FaceOf(CastSpell cast) => State.Object(cast.Card) is { } obj ? CastsBack(cast.Alternative) && !obj.Transformed && obj.Card.Back is not null ? AsBackFace(obj) : obj : null;

    /// <summary>
    /// The other faces of cards <paramref name="player"/> may play from elsewhere than the hand: "exile the top card of your
    /// library. You may play it this turn" of a Room lets its second door be cast, of a modal double-faced card its back, of an
    /// adventurer its adventure (709.3, 712.11b, 715.3). Only the front face had been offered.
    /// </summary>
    IEnumerable<LegalAction> PermittedBackActions(PlayerId player, bool sorcerySpeed)
    {
        foreach (var (permission, obj) in PermittedBacks(player).DistinctBy(x => (x.Card.Id, x.Permission.Free)).ToList())
        {
            var back = obj.Card.Back;
            var asBack = AsBackFace(obj);
            if (Forbidden(player, asBack))
                continue;
            if (back.IsLand)
            {
                if (!permission.CastOnly && sorcerySpeed && State.Player(player).LandsPlayedThisTurn < LandPlays(player))
                    yield return new PlayLand(obj.Id, Back: true);
                continue;
            }
            // (A cost the permission names is the front's: "it costs {2} less" isn't worked out for the other face.)
            if (permission is { Free: false, Cost: not null }
                || !(sorcerySpeed || back.IsInstant || back.Keywords.Contains("Flash") || AsThoughFlash(player, asBack))
                || !TargetsAvailable(SpellSlots(back), player, obj.Id) || !ModesAvailable(back, player, obj.Id))
                continue;
            if (permission is { Free: false, ForLife: false })
                foreach (var (index, alternative) in Alternatives(back).Concat(GrantedAlternatives(asBack, player)))
                    if (CanAffordAlternative(asBack, player, alternative, permission))
                        yield return new CastSpell(obj.Id, 0, Alternative: BackAlternative + index);
            if (CanAffordToCast(asBack, player, permission.Free ? permission with { Cost = ManaCost.Free } : permission))
                yield return new CastSpell(obj.Id, permission is { Free: false, ForLife: false } && back.ManaCost.X > 0
                    ? PayableX(asBack, player, ManaPayment.MaxX(State, player, CostToCast(asBack, player, back.ManaCost, null), new ManaPayment.Purpose(Spell: asBack))) : 0, permission.Free, BackFaceCast);
        }
    }

    /// <summary>The object as it is once cast as its back face.</summary>
    static GameObject AsBackFace(GameObject obj) => obj with { Card = obj.Card.Back, Transformed = true, FrontFace = obj.Card };

    /// <summary>The ways a card in the hand could be cast or played as its other face now, or as both halves fused.</summary>
    IEnumerable<LegalAction> BackFaceActions(GameObject obj, PlayerId player, bool sorcerySpeed)
    {
        var card = obj.Card;
        if (!card.BackCastableFromHand || obj.Transformed)
            yield break;
        var back = card.Back;
        var asBack = AsBackFace(obj);
        if (Forbidden(player, asBack))
            yield break;
        if (back.IsLand)
        {
            if (sorcerySpeed && State.Player(player).LandsPlayedThisTurn < LandPlays(player))
                yield return new PlayLand(obj.Id, Back: true);
            yield break;
        }
        var instantSpeed = back.IsInstant || back.Keywords.Contains("Flash") || AsThoughFlash(player, asBack);
        if (!instantSpeed && !sorcerySpeed)
            yield break;
        if (TargetsAvailable(SpellSlots(back), player, obj.Id) && ModesAvailable(back, player, obj.Id) && CanAffordToCast(asBack, player))
            yield return new CastSpell(obj.Id, back.ManaCost.X > 0 ? PayableX(asBack, player, ManaPayment.MaxX(State, player, CostToCast(asBack, player, back.ManaCost, null), new ManaPayment.Purpose(Spell: asBack))) : 0, Alternative: BackFaceCast);
        // "You may pay {w}{u}{b}{r}{g} rather than pay the mana cost for spells you cast": for the other face too.
        if (TargetsAvailable(SpellSlots(back), player, obj.Id) && ModesAvailable(back, player, obj.Id))
            foreach (var (index, alternative) in Alternatives(back).Concat(GrantedAlternatives(asBack, player)))
                if (CanAffordAlternative(asBack, player, alternative))
                    yield return new CastSpell(obj.Id, 0, Alternative: BackAlternative + index);
        // "You may cast spells with mana value less than or equal to the number of lands you control without paying their mana
        // costs" (Fires of Invention): the other face too, by its own mana value; only the front had been offered free, so
        // Stomp wasn't, beside Bonecrusher Giant.
        if ((FreeCastGrant(asBack, player).Free || FreeFromHand(asBack, player) is not null)
            && TargetsAvailable(SpellSlots(back), player, obj.Id) && ModesAvailable(back, player, obj.Id) && CanAffordFreeCast(asBack, player))
            yield return new CastSpell(obj.Id, 0, Free: true, Alternative: BackFaceCast);
        // Fuse: both halves as one spell for both costs, the first half's effects resolving before the second's.
        if (card.Layout == CardLayout.Split && card.Keywords.Contains("Fuse") && back.Keywords.Contains("Fuse")
            && TargetsAvailable(SpellSlots(card), player, obj.Id) && TargetsAvailable(SpellSlots(back), player, obj.Id) && ModesAvailable(card, player, obj.Id) && ModesAvailable(back, player, obj.Id)
            && ManaPayment.CanPay(State, player, CostToCast(obj, player, card.ManaCost.WithX(0).Plus(back.ManaCost.WithX(0)), null), HasConvoke(obj, card, player), new ManaPayment.Purpose(Spell: obj)))
            yield return new CastSpell(obj.Id, 0, Alternative: FusedCast);
    }

    /// <summary>Aftermath: a split card's second half, cast from the graveyard for its own cost at its own speed; it's exiled as it leaves the stack.</summary>
    IEnumerable<LegalAction> AftermathActions(GameObject obj, PlayerId player, bool sorcerySpeed)
    {
        if (obj.Zone != Zone.Graveyard || obj.Owner != player || obj.Transformed || obj.Card.Layout != CardLayout.Split || obj.Card.Back is not { } back || !back.Keywords.Contains("Aftermath"))
            yield break;
        var asBack = AsBackFace(obj);
        if (Forbidden(player, asBack) || !(sorcerySpeed || back.IsInstant || back.Keywords.Contains("Flash")))
            yield break;
        // "Ribbons {x}{b}{b}": x as large as can be paid, as for the half cast from the hand.
        if (TargetsAvailable(SpellSlots(back), player, obj.Id) && ModesAvailable(back, player, obj.Id) && CanAffordToCast(asBack, player))
            yield return new CastSpell(obj.Id, back.ManaCost.X > 0 ? PayableX(asBack, player, ManaPayment.MaxX(State, player, CostToCast(asBack, player, back.ManaCost, null), new ManaPayment.Purpose(Spell: asBack))) : 0, Alternative: BackFaceCast);
    }

    /// <summary>The cards on an adventure in exile whose permanent half <paramref name="player"/> could cast now, or play as the land it is (Zanarkand).</summary>
    IEnumerable<LegalAction> AdventureCastActions(PlayerId player, bool sorcerySpeed)
    {
        foreach (var obj in State.Player(player).ZoneList(Zone.Exile).Select(State.Object).Where(x => x is { Zone: Zone.Exile } && x.Chosen(OnAnAdventure) is not null).ToList())
        {
            var card = obj.Card;
            if (card.IsLand)
            {
                if (sorcerySpeed && State.Player(player).LandsPlayedThisTurn < LandPlays(player) && !Forbidden(player, obj))
                    yield return new PlayLand(obj.Id);
                continue;
            }
            if (Forbidden(player, obj) || !(sorcerySpeed || card.IsInstant || card.Keywords.Contains("Flash") || AsThoughFlash(player, obj)))
                continue;
            if (!TargetsAvailable(SpellSlots(card), player, obj.Id) || !ModesAvailable(card, player, obj.Id) || !CanAffordToCast(obj, player))
                continue;
            yield return new CastSpell(obj.Id, card.ManaCost.X > 0 ? PayableX(obj, player, ManaPayment.MaxX(State, player, CostToCast(obj, player, card.ManaCost, null), new ManaPayment.Purpose(Spell: obj))) : 0);
        }
    }

    /// <summary>
    /// Where a spell cast as a card's spell half goes as it resolves: an adventure is exiled on an adventure, so the
    /// permanent half can be cast from there; an omen is shuffled into its owner's library. False for any other spell,
    /// which goes where it would.
    /// </summary>
    bool FinishSpellHalf(GameObject resolved)
    {
        if (!resolved.Transformed || resolved.FrontFace is not { } front)
            return false;
        switch (front.Layout)
        {
            case CardLayout.Adventure:
                MoveToZone(resolved.Id, Zone.Exile);
                if (State.Object(resolved.Id) is { Zone: Zone.Exile })
                    Emit(new ChoiceRecorded(resolved.Id, OnAnAdventure, "true"));
                return true;
            case CardLayout.Omen:
                MoveToZone(resolved.Id, Zone.Library);
                Shuffle(resolved.Owner);
                return true;
            default:
                return false;
        }
    }
}

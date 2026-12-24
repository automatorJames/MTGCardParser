namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shrouded Lore, held whole with what it means.</summary>
/// <exampledoc>Shrouded Lore</exampledoc>
[WholeLine]
public class ShroudedLoreLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target opponent chooses a card in your graveyard. you may pay {b}. if you do, repeat this process except that opponent can't choose a card already chosen for ", Nib.This, ". then put the last chosen card into your hand"];

    // Target opponent chooses a card in your graveyard; you may pay {B} to repeat excluding already chosen cards; otherwise put the last chosen card into your hand.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseCards(
                Player(Ir.PlayerKind.TargetOpponent),
                1,
                new([Ir.ObjectKind.Card], [Not(Ir.Provenance.Chosen)]),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)))),
            // (With no card left to choose, paying again would change nothing: it isn't offered.)
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], [Not(Ir.Provenance.Chosen)], Zone: new("Graveyard", You)))),
                Steps(
                    new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{b}"]), You), You),
                    new Ir.Conditional(new Ir.Did(null), new Ir.Repeat(), LastChosenToHand)),
                LastChosenToHand)));

    static Ir.Effect LastChosenToHand => new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), new("Hand", You));
}

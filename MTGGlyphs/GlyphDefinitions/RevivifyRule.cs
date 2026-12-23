namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Revivify, held whole with what it means.</summary>
/// <exampledoc>Revivify</exampledoc>
[Fallback]
public class RevivifyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["roll a d20 and add the number of creature cards in your graveyard that were put there from the battlefield this turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.RollDice(
            You,
            1,
            20,
            Modifier: new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Creature],
                        With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["PutThereFromTheBattlefield"]), "ThisTurn"))],
                        Zone: new("Graveyard", You))))));
}

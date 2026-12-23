namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Flashback, held whole with what it means.</summary>
/// <exampledoc>Flashback</exampledoc>
[WholeLine]
public class FlashbackLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target instant or sorcery card in your graveyard gains ", Nib.This, " until end of turn. the ", Nib.This, " cost is equal to its mana cost. (you may cast that card from your graveyard for its ", Nib.This, " cost. then exile it"];

    // Target instant or sorcery card in your graveyard gains flashback until end of turn; its flashback cost is equal to its mana cost.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.Pump(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])],
                            Zone: new("Graveyard", You))),
                    Keywords: [new("Flashback")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.StaticAbility(new Ir.KeywordCostIsManaCost("Flashback", ThisCard))]);
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Solemn Doomguide, held whole with what it means.</summary>
/// <exampledoc>Solemn Doomguide</exampledoc>
[WholeLine]
public class SolemnDoomguideLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each creature card in your graveyard that's a cleric, rogue, warrior, and/or wizard has unearth {1}{b}. ({1}{b}: return the card to the battlefield. the creature gains haste. exile it at the beginning of the next end step or if it would leave the battlefield. unearth only as a sorcery"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.Each,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Creature],
                    With: [
                        new Ir.QualifierChoice(
                            [CreatureType.Cleric, CreatureType.Rogue, CreatureType.Warrior, CreatureType.Wizard],
                            Ir.Connective.AndOr)],
                    Zone: new("Graveyard", You))),
            Keywords: [new("Unearth", Cost: new Ir.PayMana(["{1}", "{b}"]))]));
}

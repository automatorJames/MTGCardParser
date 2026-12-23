namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Spelltwine, held whole with what it means.</summary>
/// <exampledoc>Spelltwine</exampledoc>
[WholeLine]
public class SpelltwineLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile target instant or sorcery card from your graveyard and target instant or sorcery card from an opponent's graveyard. copy those cards. cast the copies if able without paying their mana costs. exile ", Nib.This];

    // Both targets exiled, each copied where it is and the copies cast free if able (rule 707.12), then Spelltwine exiled.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])],
                                Zone: new("Graveyard", You)),
                            Binding: "#1"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])],
                                Zone: new("Graveyard", Player(Ir.PlayerKind.AnyOpponent))),
                            Binding: "#2")])),
            new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new())),
            new Ir.PlayerDoes(
                You,
                new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])), Free: true)),
            new Ir.Exile(ThisCard)));
}

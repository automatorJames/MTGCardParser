namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mizzix's Mastery, held whole with what it means.</summary>
/// <exampledoc>Mizzix's Mastery</exampledoc>
[WholeLine]
public class MizzixsMasteryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile target card that's an instant or sorcery from your graveyard. for each card exiled this way, copy it, and you may cast the copy without paying its mana cost. exile ", Nib.This];

    // As Shiko, Paragon of the Way.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])],
                        Zone: new("Graveyard", You)))),
            new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.It]))),
            new Ir.Optional(
                new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])), Free: true),
                You),
            new Ir.Exile(ThisCard)));
}

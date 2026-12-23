namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Capricious Hellraiser, held whole with what it means.</summary>
/// <exampledoc>Capricious Hellraiser</exampledoc>
[WholeLine]
public class CapriciousHellraiserLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, exile three cards at random from your graveyard. choose a noncreature, nonland card from among them and copy it. you may cast the copy without paying its mana cost"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Manner.AtRandom], Zone: new("Graveyard", You)),
                    3)),
            Steps(
                new Ir.ChooseCards(You, 1, new([Ir.ObjectKind.Card], [Not(CardType.Creature), Not(CardType.Land)]), null),
                new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])))),
            new Ir.Optional(
                new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])), Free: true),
                You)));
}

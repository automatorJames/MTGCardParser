namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Boneyard Parley, held whole with what it means.</summary>
/// <exampledoc>Boneyard Parley</exampledoc>
[WholeLine]
public class BoneyardParleyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile up to five target creature cards from graveyards. an opponent separates those cards into two piles. put all cards from the pile of your choice onto the battlefield under your control and the rest into their owners' graveyards"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard")),
                    5,
                    true,
                    Binding: "#1")),
            new Ir.SeparateIntoPiles(new Ir.Reference("#1", "those cards"), 2),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Pile]), 1),
                new("Battlefield"),
                UnderControlOf: You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Graveyard", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their"))))));
}

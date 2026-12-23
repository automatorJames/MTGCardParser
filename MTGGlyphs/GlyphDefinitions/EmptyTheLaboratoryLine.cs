namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Empty the Laboratory, held whole with what it means.</summary>
/// <exampledoc>Empty the Laboratory</exampledoc>
[WholeLine]
public class EmptyTheLaboratoryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["sacrifice x zombies, then reveal cards from the top of your library until you reveal a number of zombie creature cards equal to the number of zombies sacrificed this way. put those cards onto the battlefield and the rest on the bottom of your library in a random order"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Count, new([CreatureType.Zombie]), new Ir.Variable("X"))),
            new Ir.RevealUntil(
                You,
                "Reveal",
                new("Library"),
                new Ir.PlayerAction(
                    You,
                    "Reveal",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Creature, CreatureType.Zombie])),
                    Count: new Ir.Special("ThatMany"))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], [CardType.Creature, CreatureType.Zombie, Ir.AffectedThisWay.RevealedThisWay])),
                new("Battlefield")),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                new("Library", You, "Bottom", "RandomOrder"))));
}

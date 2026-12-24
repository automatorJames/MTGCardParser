namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Thranduil's Decree, held whole with what it means.</summary>
/// <exampledoc>Thranduil's Decree</exampledoc>
[WholeLine]
public class ThranduilsDecreeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter target spell. if a permanent spell is countered this way, exile it instead of putting it into its owner's graveyard. you may cast that card without paying its mana cost for as long as it remains exiled"];

    // 'instead of the graveyard' as a direct exile step.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.CounterSpell(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell]), Binding: "#1"),
                new("Exile"),
                Only: new([Ir.ObjectKind.Spell], [CardType.Permanent])),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [CardType.Permanent])),
                    "Countered"),
                // (The "may" is the permission's own: nothing is asked as this resolves.)
                new Ir.MayPlayFrom(
                    You,
                    [new("Cast", new Ir.Reference("#1", "that card", "spell"))],
                    new("Exile"),
                    true,
                    Duration: new Ir.While(new Ir.IsInZone(new Ir.Reference("#1", "it", "spell"), new("Exile")))))));
}

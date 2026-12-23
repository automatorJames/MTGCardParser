namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kheru Spellsnatcher, held whole with what it means.</summary>
/// <exampledoc>Kheru Spellsnatcher</exampledoc>
[WholeLine]
public class KheruSpellsnatcherLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature is turned face up, counter target spell. if that spell is countered this way, exile it instead of putting it into its owner's graveyard. you may cast that card without paying its mana cost for as long as it remains exiled"];

    // The spell countered goes to exile in place of the graveyard, as the trigger's own; that card may then be cast free while it stays exiled.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["IsTurnedFaceUp"]),
        Steps(
            new Ir.CounterSpell(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell]), Binding: "#2"),
                new("Exile")),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.Reference("#2", "that card"),
                    Free: true,
                    Duration: new Ir.While(new Ir.Did(new Ir.Remains(new Ir.Reference("#2", "it", "target spell"), "Exiled")))),
                You)));
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fumble, held whole with what it means.</summary>
/// <exampledoc>Fumble</exampledoc>
[WholeLine]
public class FumbleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return target creature to its owner's hand. gain control of all auras and equipment that were attached to it, then attach them to another creature"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its")))),
            new Ir.GainControl(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CreatureType.Aura, CreatureType.Equipment],
                        With: [new Ir.Related(Ir.Relation.AttachedTo, new Ir.Reference("#1", "it"))]),
                    Binding: "#2")),
            new Ir.Attach(new Ir.Reference("#2", "them"), new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])))));
}

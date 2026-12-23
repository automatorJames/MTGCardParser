namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vronos, Masked Inquisitor, held whole with what it means.</summary>
/// <exampledoc>Vronos, Masked Inquisitor</exampledoc>
[WholeLine]
public class VronosMaskedInquisitorSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−7]: target artifact you control becomes a 9/9 construct artifact creature and gains vigilance, indestructible, and \"this creature can't be blocked"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -7,
        Steps(
            new Ir.Animate(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Artifact], Controller: YouControl), Binding: "#1"),
                9,
                9,
                Subtypes: ["Construct"],
                Types: ["Artifact", "Creature"]),
            new Ir.Pump(new Ir.Reference("#1", "it"), Keywords: [new("Vigilance"), new("Indestructible")]),
            new Ir.GrantAbility(
                new Ir.Reference("#1", "it"),
                new Ir.StaticAbility(new Ir.CombatRestriction(ThisCard, ["BeBlocked"])))));
}

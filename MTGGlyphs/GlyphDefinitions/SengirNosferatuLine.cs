namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sengir Nosferatu, held whole with what it means.</summary>
/// <exampledoc>Sengir Nosferatu</exampledoc>
[WholeLine]
public class SengirNosferatuLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{b}, exile this creature: create a 1/2 black bat creature token with flying. it has \"{1}{b}, sacrifice this token: return an exiled card named ", Nib.This, " to the battlefield under its owner's control"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}", "{b}"]), new Ir.ActionCost(new Ir.Exile(ThisCard))],
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Creature"],
                ["Bat"],
                ["Black"],
                1,
                2,
                Keywords: [new("Flying")],
                Abilities: [
                    new Ir.ActivatedAbility(
                        [new Ir.PayMana(["{1}", "{b}"]), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([Ir.ObjectKind.Card], With: [new Ir.Named("Sengir Nosferatu")], Zone: new("Exile")),
                                1,
                                Binding: "#1"),
                            new("Battlefield"),
                            UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its"))))]),
            1));
}

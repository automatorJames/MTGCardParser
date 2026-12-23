namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Balthor the Defiled, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Balthor the Defiled</exampledoc>
[Fallback]
public class BalthorTheDefiledRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{b}{b}{b}, exile balthor: each player returns all black and all red creature cards from their graveyard to the battlefield"];

    // Each player's returned cards enter under their own (the owner's) control.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{b}", "{b}", "{b}"]), new Ir.ActionCost(new Ir.Exile(ThisCard))],
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Creature],
                    With: [new Ir.QualifierChoice([ManaColor.Black, ManaColor.Red])],
                    Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))),
                Binding: "#1"),
            new("Battlefield"),
            UnderControlOf: Player(Ir.PlayerKind.OwnerOf)));
}

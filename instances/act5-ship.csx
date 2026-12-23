// The ship to the Mortaz Desert. Boarding opens two minutes before it sails; the passengers are
// warned as the departure nears, and once it sails the service lands them at the desert harbour.
// The client knows the deck as map 155, drawn on grid 148.
public class Act5Ship : ShipScript
{
    private const short Sailor = 1350;
    private const short ShownDeck = 155;

    public Act5Ship()
        : base(TimeSpan.FromMinutes(2))
    {
        Definition = InstanceDefinitionBuilder.Named(0, "act5-ship", "act5-ship")
            .WithMapRoom(148, ShownDeck, out _, Sailor)
            .BoardedOn(22, 34, 3)
            .Build();
    }
}

return new Act5Ship();

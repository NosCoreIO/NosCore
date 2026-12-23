// The Mukrash, from the Mortaz Desert Port to Moritius.
public class Mukrash : MoritiusShipScript
{
    private const short Propga = 3109;
    private const short OrcTownsman = 3080;
    private const short OrcTownswoman = 3081;

    public Mukrash()
        : base(TimeSpan.FromSeconds(60))
    {
        Definition = InstanceDefinitionBuilder.Named(0, "moritius-ship-mukrash", "moritius-ship-mukrash")
            .WithMapRoom(2629, out _, Propga, OrcTownsman, OrcTownswoman)
            .BoardedOn(6, 22)
            .Build();
    }
}

return new Mukrash();

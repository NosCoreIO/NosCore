//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Map;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Lockers;

// Button ids run from 1 to 99999 and are unique within their room.
[UsedImplicitly]
public sealed class PlaceButtonHandler : IScriptVerbHandler<PlaceButtonVerb>
{
    public void Handle(ScriptedInstanceRun run, PlaceButtonVerb verb)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(verb.Button, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(verb.Button, MapButton.LastId);
        var room = run.Room(verb.Room);
        var placed = new MapButton
        {
            MapButtonId = verb.Button,
            PositionX = verb.At.X,
            PositionY = verb.At.Y,
            OffVNum = verb.OffVNum,
            OnVNum = verb.OnVNum,
            Toggles = verb.Toggles,
            TurnsBack = verb.Kind == ButtonKind.Lever && !verb.Toggles && run.LeversTurnBack,
            Kind = verb.Kind
        };
        run.OnRoomLater(room, () =>
        {
            room.Buttons[verb.Button] = placed;
            return room.SendPacketAsync(placed.GenerateIn());
        });
        if (run.CountsTowardsObjective(placed))
        {
            run.LockerChangedLater(verb.Room);
        }
    }
}

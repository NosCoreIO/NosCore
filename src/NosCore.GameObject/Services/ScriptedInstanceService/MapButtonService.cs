//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Map;
using NosCore.Instances.Abstractions;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.PathFinder.Interfaces;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public sealed class MapButtonService(IScriptedInstanceService scriptedInstanceService, IHeuristic distanceCalculator,
        IClock clock) : IMapButtonService
    {
        public const int PullDelay = 2000;

        public async Task<bool> PressAsync(PlayerComponentBundle character, long visualId)
        {
            if (visualId is < 1 or > MapButton.LastId
                || !character.MapInstance.Buttons.TryGetValue((int)visualId, out var button))
            {
                return false;
            }

            if (!InReach(character, button))
            {
                return true;
            }

            if (button.IsOn && !button.Toggles)
            {
                if (button.Kind == ButtonKind.Sculpture)
                {
                    await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ThatWontMoveAnymore));
                }

                return true;
            }

            var now = clock.GetCurrentInstant();
            if (button.BarType == DelayPacketType.Button && character.PendingDelayType == DelayPacketType.Button
                && ReferenceEquals(character.PendingDelayTarget, button) && now < character.PendingDelayReadyAt)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ThisObjectIsAlreadyInUse));
                return true;
            }

            await character.StartDelayAsync(new DelayPacket
            {
                Delay = PullDelay,
                Type = button.BarType,
                Packet = new GitPacket { ButtonId = button.MapButtonId }
            }, button, now);
            return true;
        }

        public async Task UseAsync(PlayerComponentBundle character, int buttonId)
        {
            var mapInstance = character.MapInstance;
            if (!mapInstance.Buttons.TryGetValue(buttonId, out var button) || !InReach(character, button))
            {
                return;
            }

            if (!character.TryCompleteDelay(button.BarType, button, clock.GetCurrentInstant()))
            {
                if (button.BarType == DelayPacketType.Button && (!button.IsOn || button.Toggles))
                {
                    await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ThisObjectHasNotBeenUsedYet));
                }

                return;
            }

            if (scriptedInstanceService.GetRun(mapInstance.MapInstanceId) is { } run)
            {
                await run.UseButtonAsync(mapInstance.MapInstanceId, buttonId, character.VisualId);
            }
        }

        private bool InReach(PlayerComponentBundle character, MapButton button)
        {
            return distanceCalculator.GetDistance((character.PositionX, character.PositionY),
                (button.PositionX, button.PositionY)) < 8;
        }
    }
}

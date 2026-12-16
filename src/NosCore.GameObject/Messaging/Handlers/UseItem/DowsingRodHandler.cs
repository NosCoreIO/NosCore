//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    // A dowsing rod used inside a scripted instance, such as the ones Fafnir's paws throw: a second's search, then
    // the rod answers from the cell the run hides, and one rod is used up.
    [UsedImplicitly]
    [OnItemEffect(DowsingRod)]
    public sealed class DowsingRodHandler(IScriptedInstanceService scriptedInstanceService, IClock clock)
    {
        // The effect the item data gives a dowsing rod, an Etc item.
        public const ItemEffectType DowsingRod = (ItemEffectType)4;

        public const GuriPacketType Dowsed = (GuriPacketType)702;

        [UsedImplicitly]
        public Task Handle(ItemUsedEvent evt)
        {
            var character = evt.ClientSession.Character;
            if (evt.InventoryItem.Type != NoscorePocketType.Etc
                || scriptedInstanceService.GetRun(character.MapInstance.MapInstanceId) == null)
            {
                return Task.CompletedTask;
            }

            return character.StartDelayAsync(new DelayPacket
            {
                Delay = 1000,
                Type = DelayPacketType.Exploration,
                Packet = new ClientGuriPacket { Type = Dowsed }
            }, evt.InventoryItem.ItemInstanceId, clock.GetCurrentInstant());
        }
    }

    [UsedImplicitly]
    [OnGuri(DowsingRodHandler.Dowsed)]
    public sealed class DowsingRodGuriHandler(IScriptedInstanceService scriptedInstanceService, IClock clock)
    {
        // The rod's search, then a question mark: nothing here, move and search again.
        private const int SearchEffect = 820;
        private const int NothingHereEffect = 6009;
        private const SayColorType RodLine = (SayColorType)10;
        private const SayColorType FoundLine = (SayColorType)0;

        // How far from the hidden cell a rod still finds it, as far as the breath that cell spares.
        private const int FindsWithin = 1;

        [UsedImplicitly]
        public async Task Handle(GuriPacketReceivedEvent evt)
        {
            if (!evt.ClientSession.HasPlayerEntity)
            {
                return;
            }

            var character = evt.ClientSession.Character;
            if (character.PendingDelayTarget is not Guid rodId
                || !character.TryCompleteDelay(DelayPacketType.Exploration, rodId, clock.GetCurrentInstant())
                || character.InventoryService.LoadByItemInstanceId(rodId) is not { } rod)
            {
                return;
            }

            // As on the official servers (2026-12-16): found, the finder reads it (sayi 0 2290) and the whole map sees the
            // circle on the floor (eff_g 821 9996 x y 0); otherwise "can't find anything" (sayi 10 2268) and the question
            // mark over the character (eff 6009), whether a circle is hidden elsewhere or not.
            var hidden = scriptedInstanceService.GetRun(character.MapInstance.MapInstanceId)?.SafeCircleIn(character.MapInstance.MapInstanceId);
            await character.MapInstance.SendPacketAsync(character.GenerateEff(SearchEffect));
            if (hidden is { } cell && Math.Max(Math.Abs(character.PositionX - cell.X), Math.Abs(character.PositionY - cell.Y)) <= FindsWithin)
            {
                await character.SendPacketAsync(character.GenerateSayi(FoundLine, Game18NConstString.TheresASafeCircleHere));
                await character.MapInstance.SendPacketAsync(SafeCircle.Shown(SafeCircle.Found, cell.X, cell.Y));
            }
            else
            {
                await character.SendPacketAsync(character.GenerateSayi(RodLine, Game18NConstString.CantFindAnything));
                await character.MapInstance.SendPacketAsync(character.GenerateEff(NothingHereEffect));
            }

            await character.UseUpOneAsync(rod);
        }
    }
}

//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Core.I18N;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemInfoService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using NosCore.Core.Observability;
using System.Collections.Generic;

namespace NosCore.GameObject.Messaging.Handlers.Guri
{
    [UsedImplicitly]
    [OnGuri(GuriPacketType.TextInputReply)]
    public sealed class SpeakerHandler(IInventoryService inventoryService,
        ILogger<SpeakerHandler> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage,
        ISessionRegistry sessionRegistry,
        IPenaltyService penaltyService,
        IItemInfoService itemInfoService)
    {
        // The window the speaker opens, which the client's reply repeats.
        public const uint TextInputArgument = 3;

        private static string CraftMessage(string[] valueSplit)
        {
            var message = string.Join(' ', valueSplit);
            if (message.Length > 120)
            {
                message = message.Substring(0, 120);
            }
            return message.Trim();
        }

        private const byte SpeakerOratorSlot = 17;

        private Task BroadcastToListenersAsync(IPacket packet, string senderChannelId) =>
            Task.WhenAll(sessionRegistry.GetCharacters(c => !c.HeroChatBlocked && c.Channel?.Id != senderChannelId)
                .Select(async c =>
                {
                    try
                    {
                        await c.SendPacketAsync(packet);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, logLanguage[LogLanguageKey.SPEAKER_MESSAGE_FAILED], c.CharacterId);
                        NosCoreMetrics.RecordFailure(FailureBoundary.GameEvent);
                    }
                }));

        [UsedImplicitly]
        public async Task Handle(GuriPacketReceivedEvent evt)
        {
            var packet = evt.Packet;
            var session = evt.ClientSession;
            if (packet.Argument != TextInputArgument || session.Character.OpenSpeakerSlot is not { } speakerSlot)
            {
                return;
            }

            session.Character.OpenSpeakerSlot = null;
            var inv = session.Character.Inventory.LoadBySlotAndType(speakerSlot, NoscorePocketType.Etc);
            if (inv?.ItemInstance?.Item?.Effect != ItemEffectType.Speaker)
            {
                logger.LogError(string.Format(logLanguage[LogLanguageKey.ITEM_NOT_FOUND],
                    NoscorePocketType.Etc, speakerSlot));
                return;
            }

            if (await penaltyService.RefuseMutedSpeakerAsync(session))
            {
                return;
            }

            var data = packet.Value;
            var valueSplit = (data ?? string.Empty).Split(' ');
            if (packet.Data == 999)
            {
                InventoryItemInstance? deeplink = null;
                if (short.TryParse(valueSplit[1], out var slot) &
                    Enum.TryParse<NoscorePocketType>(valueSplit[0], out var type))
                {
                    deeplink = session.Character.Inventory.LoadBySlotAndType(slot, type);
                }
                if (deeplink == null)
                {
                    logger.LogError(string.Format(logLanguage[LogLanguageKey.ITEM_NOT_FOUND], type, slot));
                    return;
                }
                var item = deeplink.ItemInstance;
                await BroadcastToListenersAsync(new SayItemtPacket
                {
                    VisualType = VisualType.Player,
                    VisualId = session.Character.VisualId,
                    OratorSlot = SpeakerOratorSlot,
                    Type = 1,
                    ItemVNum = item.ItemVNum,
                    VisualName = session.Character.Name,
                    Message = CraftMessage(valueSplit.Skip(2).ToArray()),
                    ItemInfo = itemInfoService.GenerateInfo(item) ?? new IconInfoPacket { IconId = item.ItemVNum },
                }, session.ConnectedChannel.Id);
            }
            else
            {
                await BroadcastToListenersAsync(new SaytPacket
                {
                    VisualType = VisualType.Player,
                    VisualId = session.Character.VisualId,
                    Type = SayColorType.LightPurple,
                    VisualName = session.Character.Name,
                    Message = CraftMessage(valueSplit),
                }, session.ConnectedChannel.Id);
            }

            await session.Character.UseUpOneAsync(inventoryService, inv);
        }
    }
}

//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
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
        IItemInfoService itemInfoService,
        IClock clock)
    {
        // The window the speaker opens, which the client's reply repeats.
        public const uint TextInputArgument = 3;

        private const int MaxMessageLength = 120;

        // The client fills this with the linked item's name when it formats the line.
        private const string LinkedItemPlaceholder = "{%s}";

        private static string CraftMessage(string? value)
        {
            var message = value ?? string.Empty;
            if (message.Length > MaxMessageLength)
            {
                message = message[..MaxMessageLength];
            }
            return message.Trim();
        }

        // The client formats a line that links an item, so only the item's place may be a format specifier.
        private static string CraftLinkedMessage(string? value)
        {
            var message = CraftMessage(value);
            var start = message.IndexOf('{');
            var end = start < 0 ? -1 : message.IndexOf('}', start);
            return end < 0
                ? EscapeFormat(message)
                : EscapeFormat(message[..start]) + LinkedItemPlaceholder + EscapeFormat(message[(end + 1)..]);
        }

        private static string EscapeFormat(string text) => text.Replace("%", "%%");

        private const byte SpeakerOratorSlot = 17;
        private const byte NumberArgument = 4;
        private static readonly Duration Cooldown = Duration.FromSeconds(60);

        private Task BroadcastToListenersAsync(IPacket packet) =>
            Task.WhenAll(sessionRegistry.GetCharacters(c => !c.HeroChatBlocked)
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
            if (packet.Argument != TextInputArgument || !session.HasPlayerEntity
                || session.Character.OpenSpeakerSlot is not { } speakerSlot)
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

            var now = clock.GetCurrentInstant();
            if (session.Character.SpeakerReadyAt > now)
            {
                await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Green, Game18NConstString.RemainingCooldownSeconds,
                    NumberArgument, (int)Math.Ceiling((session.Character.SpeakerReadyAt - now).TotalSeconds)));
                return;
            }

            if (packet is { LinkedItemPocket: { } linkedPocket, LinkedItemSlot: { } linkedSlot })
            {
                var pocket = (NoscorePocketType)linkedPocket;
                var deeplink = session.Character.Inventory.LoadBySlotAndType(linkedSlot, pocket);
                if (deeplink == null)
                {
                    logger.LogError(string.Format(logLanguage[LogLanguageKey.ITEM_NOT_FOUND], pocket, linkedSlot));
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
                    Message = CraftLinkedMessage(packet.Value),
                    ItemInfo = itemInfoService.GenerateInfo(item) ?? new IconInfoPacket { IconId = item.ItemVNum },
                });
            }
            else
            {
                await BroadcastToListenersAsync(new SaytPacket
                {
                    VisualType = VisualType.Player,
                    VisualId = session.Character.VisualId,
                    Type = SayColorType.LightPurple,
                    VisualName = session.Character.Name,
                    Message = CraftMessage(packet.Value),
                });
            }

            session.Character.SpeakerReadyAt = now.Plus(Cooldown);
            await session.Character.UseUpOneAsync(inventoryService, inv);
        }
    }
}

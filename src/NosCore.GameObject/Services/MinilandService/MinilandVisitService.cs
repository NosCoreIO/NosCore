//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapSpotService;
using NosCore.Packets.ClientPackets.Miniland;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Services.MinilandService;

public class MinilandVisitService(IInventoryService inventoryService, ISessionRegistry sessionRegistry, IMinilandService minilandService,
        IMinilandRegistry minilandRegistry, IBlacklistCacheService blacklistCache, IFriendHub friendHub, IMapChangeService mapChangeService, IMapSpotCatalog mapSpots, IClock clock)
    : IMinilandVisitService
{
    public async Task InviteAsync(ClientSession owner, string characterName)
    {
        if (string.IsNullOrWhiteSpace(characterName))
        {
            return;
        }

        var character = owner.Character;
        var miniland = minilandService.GetMiniland(character.CharacterId);
        if (character.MapInstanceId != miniland.MapInstanceId)
        {
            await owner.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.InvitationOnlyPossibleInMiniland));
            return;
        }

        if (miniland.State == MinilandState.Lock)
        {
            await owner.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CanNotInviteInLockedMiniland));
            return;
        }

        if (miniland.IsFull(sessionRegistry))
        {
            await owner.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CanNotInviteInFullMiniland));
            return;
        }

        if (!sessionRegistry.TryGetCharacterNamed(characterName, owner.Account.Language, out var target))
        {
            await owner.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.PlayerIsNotLoggedIn));
            return;
        }

        if (target.CharacterId == character.CharacterId || target.MinilandInviteBlocked)
        {
            await owner.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.PlayerCanNotBeInvited));
            return;
        }

        if (await blacklistCache.IsBlacklistedEitherWayAsync(character.CharacterId, target.CharacterId))
        {
            await owner.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.AlreadyBlacklisted));
            return;
        }

        if (!await character.TryStartInviteAsync(InviteType.Miniland, target.CharacterId, clock))
        {
            return;
        }

        var question = new Dlgi2Packet
        {
            YesPacket = new MJoinPacket { Type = VisualType.Player, VisualId = character.CharacterId },
            NoPacket = new MJoinPacket { Type = VisualType.Npc, VisualId = character.CharacterId },
            Question = Game18NConstString.HasInvitedToMiniland,
            ArgumentType = 1,
            Game18NArguments = { character.Name }
        };
        if (!character.MinilandInviteCharacterIds.TryAdd(target.CharacterId, target.CharacterId))
        {
            await target.SendPacketAsync(question);
            return;
        }

        var seed = character.Inventory.Values
            .Where(s => s.ItemInstance.Item.Material == MaterialType.SeedOfPower)
            .OrderBy(s => s.Type).ThenBy(s => s.Slot)
            .FirstOrDefault();
        if (seed == null)
        {
            character.MinilandInviteCharacterIds.TryRemove(target.CharacterId, out _);
            await owner.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotEnoughSeedToInvite));
            return;
        }

        await character.UseUpOneAsync(inventoryService, seed);
        await target.SendPacketAsync(question);
    }

    public async Task JoinAsync(ClientSession visitor, VisualType answer, long ownerId)
    {
        var character = visitor.Character;
        var ownerOnline = sessionRegistry.TryGetCharacter(s => s.VisualId == ownerId, out var owner);

        // A miniland invitation's Cancel answers with a non-player type: it only drops the invitation.
        if (answer != VisualType.Player)
        {
            RequestInProgress.Settle();
            if (ownerOnline)
            {
                owner.MinilandInviteCharacterIds.TryRemove(character.CharacterId, out _);
            }

            return;
        }

        if (character.InExchangeOrShop)
        {
            if (character.InShop)
            {
                await visitor.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CannotMinilandInShop));
            }

            return;
        }

        // Only from the open world or another miniland: an instance has its own way out.
        if (!character.MapInstance.Kind.IsOpenWorld
            && minilandService.GetMinilandFromMapInstanceId(character.MapInstance.MapInstanceId) == null)
        {
            await visitor.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CanNotBeUsedHere));
            return;
        }

        // An owner leaving the game loses the miniland while still being found online.
        if (!ownerOnline || minilandRegistry.GetByCharacterId(ownerId) is not { } miniland)
        {
            await visitor.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CannotFindOppositeNumber));
            return;
        }

        if (owner.MinilandInviteCharacterIds.ContainsKey(character.CharacterId))
        {
            if (miniland.State == MinilandState.Lock)
            {
                await visitor.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.MinilandLocked));
                return;
            }

            if (miniland.IsFull(sessionRegistry))
            {
                await visitor.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.MinilandFull));
                return;
            }

            if (mapSpots.Find(MapSpotType.MinilandArrival) is { } invitedArrival && owner.MinilandInviteCharacterIds.TryRemove(character.CharacterId, out _))
            {
                await mapChangeService.EnterMinilandAsync(visitor, miniland, invitedArrival, () => Task.FromResult(true));
            }

            return;
        }

        var friendList = await friendHub.GetFriendsAsync(character.CharacterId);
        if (!friendList.Any(s => s.CharacterId == ownerId))
        {
            return;
        }

        var mayEnter = miniland.State == MinilandState.Open
            || (miniland.State == MinilandState.Private
                && friendList.Any(f => f.RelationType != CharacterRelationType.Blocked && f.CharacterId == owner.VisualId));
        if (!mayEnter)
        {
            await visitor.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.MinilandLocked));
            return;
        }

        if (miniland.IsFull(sessionRegistry))
        {
            await visitor.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.MinilandFull));
            return;
        }

        if (mapSpots.Find(MapSpotType.MinilandArrival) is { } arrival)
        {
            await mapChangeService.EnterMinilandAsync(visitor, miniland, arrival, () => Task.FromResult(true));
        }
    }
}

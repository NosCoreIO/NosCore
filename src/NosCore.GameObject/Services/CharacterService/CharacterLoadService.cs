//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Algorithm.HpService;
using NosCore.Algorithm.MpService;
using NosCore.Algorithm.SpeedService;
using NosCore.Core.Configuration;
using NosCore.Core.I18N;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Networking.SessionGroup;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService
{
    public class CharacterLoadService(
            IMapInstanceAccessorService mapInstanceAccessorService, IDao<ScriptDto, Guid> scriptDao,
            IHpService hpService, IMpService mpService, ISpeedService speedService,
            IVitalityService vitalityService, ISessionGroupFactory sessionGroupFactory,
            IEnumerable<ICharacterPart> parts, LadderCatalog ladders, IGameLanguageLocalizer gameLanguageLocalizer)
        : ICharacterLoadService
    {
        // A character saved inside a wall cannot walk out by itself.
        private const int WayOutReach = 10;

        private readonly ICharacterPart[] _parts = parts.OrderBy(p => p.Order).ToArray();

        public async Task<PlayerComponentBundle> LoadAsync(ClientSession session, CharacterDto character)
        {
            if (mapInstanceAccessorService.GetArenaById(character.MapId)?.Portals.FirstOrDefault() is { } arenaExit)
            {
                character.MapId = arenaExit.DestinationMapId;
                character.MapX = arenaExit.DestinationX;
                character.MapY = arenaExit.DestinationY;
            }

            var mapInstance = mapInstanceAccessorService.GetBaseMapById(character.MapId)
                ?? throw new InvalidOperationException($"Map {character.MapId} is not loaded.");
            if (mapInstance.Map.NearestWalkableCell(character.MapX, character.MapY, WayOutReach) is { } openGround)
            {
                (character.MapX, character.MapY) = openGround;
            }

            var script = character.CurrentScriptId != null
                ? await scriptDao.FirstOrDefaultAsync(s => s.Id == character.CurrentScriptId)
                : null;


            var world = mapInstance.EcsWorld;
            var playerEntity = world.CreatePlayer(new PlayerSpawn(
                character,
                session.Account,
                script,
                mapInstance.MapInstanceId,
                character.MapX,
                character.MapY,
                (int)hpService.GetHp(character.Class, character.Level),
                (int)mpService.GetMp(character.Class, character.Level),
                speedService.GetSpeed(character.Class),
                session.Account.Authority == AuthorityType.Moderator
                    ? $"[{gameLanguageLocalizer[LanguageKey.SUPPORT, session.Account.Language]}]"
                    : string.Empty));

            var group = new Group(GroupType.Group, sessionGroupFactory);
            world.AddComponent(playerEntity, new PlayerNetworkComponent(session, session.Channel));
            world.AddComponent(playerEntity, new PlayerContextComponent(mapInstance, group, null, ladders));
            world.AddComponent(playerEntity, new PlayerInventoryComponent(
                new InventoryService.Inventory(),
                new ConcurrentDictionary<short, CharacterSkill>(),
                new ConcurrentDictionary<Guid, CharacterQuest>(),
                new ConcurrentDictionary<byte, short>(),
                new List<QuicklistEntryDto>(),
                new List<StaticBonusDto>(),
                new List<TitleDto>(),
                new List<RespawnDto>()));
            world.AddComponent(playerEntity, new PlayerSocialComponent(
                new ConcurrentDictionary<long, GroupInvitation>(),
                Guid.NewGuid(),
                null,
                null,
                new ConcurrentDictionary<long, long>(),
                new ConcurrentDictionary<long, long>(),
                new ConcurrentDictionary<long, Guid>(),
                new ConcurrentDictionary<long, Instant>(),
                null,
                new Dictionary<(InviteType Type, long TargetId), Instant>(),
                new ConcurrentDictionary<long, long>(),
                new ConcurrentDictionary<long, long>(),
                new ConcurrentDictionary<long, bool>()));
            world.AddComponent(playerEntity, new PlayerMatesComponent(new ConcurrentDictionary<long, Mate>()));

            try
            {
                session.SetPlayerEntity(playerEntity, world);
                var player = session.Character;
                group.JoinGroup(player);

                foreach (var part in _parts)
                {
                    await part.LoadAsync(player);
                }

                // Skills, lasting buffs and the family each raise the maximum, so the saved HP and MP are
                // only held to it once all of them are back.
                vitalityService.Refresh(player);
                if (player.Hp > player.MaxHp)
                {
                    player.Hp = player.MaxHp;
                }

                if (player.Mp > player.MaxMp)
                {
                    player.Mp = player.MaxMp;
                }

                return player;
            }
            catch
            {
                // Left on the session, the half-loaded character would be saved on disconnect and lose what was not read yet.
                await session.ClearPlayerEntityAsync();
                throw;
            }
        }
    }
}

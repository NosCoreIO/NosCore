//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.GroupService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Map
{
    // The level-up only allows champion levels; arriving in the Forgotten Archipelago opens them.
    [UsedImplicitly]
    public sealed class ChampionUnlockHandler(IHeroExperienceService heroExperienceService, ILevelService levelService,
        IVitalityService vitalityService, IPubSubHub pubSubHub, List<TeleporterDto> teleporters)
    {
        [UsedImplicitly]
        public async Task HandleAsync(MapInstanceEnteredEvent evt)
        {
            var character = evt.ClientSession.Character;
            if (character.HeroLevel > 0
                || character.Level < heroExperienceService.MinCharacterLevel
                || !teleporters.Any(t => t.Runner == NrunRunnerType.GoToForgottenArchipelago && t.MapId == evt.MapInstance.Map.MapId))
            {
                return;
            }

            character.HeroLevel = 1;
            character.HeroLevelXp = 0;
            vitalityService.Refresh(character);

            await character.SendPacketAsync(character.GenerateStat());
            await character.SendPacketAsync(character.GenerateStatInfo());
            await character.SendPacketAsync(levelService.GenerateLev(character));
            await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.HeroLevelUnlocked));
            await character.RefreshGroupPanelsAsync();

            if (character.Family is { } family)
            {
                await pubSubHub.SendMessageAsync(new FamilyMemberLevelData
                {
                    FamilyId = family.FamilyId,
                    CharacterId = character.CharacterId,
                    Level = character.Level,
                    HeroLevel = character.HeroLevel
                });
            }
        }
    }
}

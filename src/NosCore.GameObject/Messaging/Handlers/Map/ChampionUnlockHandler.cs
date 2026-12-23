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
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.PlayerRefreshService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Map
{
    // The level-up only allows champion levels; arriving in the Forgotten Archipelago opens them.
    [UsedImplicitly]
    public sealed class ChampionUnlockHandler(IHeroExperienceService heroExperienceService, IPlayerRefreshService playerRefresh,
        IVitalityService vitalityService, List<TeleporterDto> teleporters)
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

            await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.HeroLevelUnlocked));
            await playerRefresh.ShowAsync(character, PlayerChange.ChampionLevel);
        }
    }
}

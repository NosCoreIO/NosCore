//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using NosCore.Algorithm.LevelRequirementService;
using NosCore.Algorithm.ReputationService;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Algorithm.DignityService;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.UI;
using NosCore.GameObject.Services.EquipmentService;

namespace NosCore.GameObject.Messaging.Handlers.PlayerFell
{
    // Anywhere without rules of its own, the revive question waits 30 seconds, then sends the player
    // to the save point. A fall to an enemy in Glacernon costs no dignity, counts toward the faction
    // war and asks nothing: the player is sealed for a while and then goes back to their citadel.
    //
    // Dialog text id depends on level:
    //   - lvl <= 20: ContinueHereFree (570)      — revive in place is free.
    //   - lvl >  20: ContinueHereTenSeeds (571)  — costs 10x Seed of Power.
    [UsedImplicitly]
    [OnPlayerFellIn(MapInstanceType.BaseMapInstance)]
    [OnPlayerFellIn(MapInstanceType.NormalInstance)]
    [OnPlayerFellIn(MapInstanceType.FamilyRaidInstance)]
    public sealed class OpenWorldFallHandler(IFactionWarService factionWarService, IQuestService questService,
        IDignityService dignityService, IEquipmentStatsService equipmentStatsService,
        IPlayerRevivalService playerRevivalService, IPenaltyService penaltyService,
        IReputationService reputationService, ILevelRequirementService levelRequirementService,
        ISessionRegistry sessionRegistry, IGameEventDispatcher gameEvents)
    {
        private const int DeathEffect = 4269;

        [UsedImplicitly]
        public async Task Handle(PlayerFellEvent evt)
        {
            var player = evt.Player;
            PlayerComponentBundle? killer = evt.Killer.ControllingPlayer(sessionRegistry) is { } other && other.CharacterId != player.CharacterId
                ? other
                : null;
            PlayerComponentBundle? factionEnemy = null;
            if (player.MapInstance is { IsAct4: true } && killer is { } enemy)
            {
                if (await factionWarService.RecordKillAsync(enemy, player))
                {
                    factionEnemy = enemy;
                }
            }
            else
            {
                await player.LoseDignityAsync(dignityService, gameEvents, player.DeathDignityPenalty(dignityService, equipmentStatsService));
            }

            if (killer is { } winner)
            {
                var transfer = player.PvpDeathReputationLoss(reputationService, equipmentStatsService);
                var shownBefore = player.ShownIcon;
                player.Reputation -= transfer;
                await player.SendPacketAsync(player.GenerateSayi(SayColorType.Red, Game18NConstString.ReputationReduced, 4, transfer));
                await player.ShowIconChangeAsync(shownBefore);
                if (transfer > 0 && await winner.MayGainReputationAsync(penaltyService))
                {
                    await winner.SetReputationAsync(winner.Reputation + transfer);
                }
            }

            await player.SendPacketAsync(player.GenerateStat());
            await player.SendPacketAsync(player.GenerateFd());
            await player.SendPacketAsync(new EffObPacket { EffectId = DeathEffect });

            if (factionEnemy is { } defeatedBy)
            {
                playerRevivalService.SealUntilReturn(player);
                await questService.OnEnemyPlayerDefeatedAsync(defeatedBy);
                return;
            }

            var question = levelRequirementService.RevivesForFree(player.Level)
                ? Game18NConstString.ContinueHereFree
                : Game18NConstString.ContinueHereTenSeeds;

            await player.SendPacketAsync(new DlgiPacket
            {
                YesPacket = new RevivalPacket { Type = RevivalType.InPlace },
                NoPacket = new RevivalPacket { Type = RevivalType.AtSavePoint },
                Question = question,
            });
            playerRevivalService.ReviveAtSavePointUnlessAnswered(player);
        }
    }
}

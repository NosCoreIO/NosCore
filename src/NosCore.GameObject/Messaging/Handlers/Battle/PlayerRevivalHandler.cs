//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.ReputationService;
using System;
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
using NosCore.GameObject.Services.LandOfDeathService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.RainbowBattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Ecs.Components;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // Player death flow: zero HP/MP, apply the dignity penalty, broadcast the
    // refreshed stats, then ask the client which revive branch to take via a `dlgi`
    // dialog. The client routes the yes/no answer back as a `revival` client packet,
    // which RevivalPacketHandler turns into the actual tp + revive + stat sequence.
    //
    // A fall in an arena costs neither dignity nor reputation; the fighter is offered a paid revive
    // on the spot instead. A fall in an Instant Combat is out of it: back where they came from with 1 HP.
    // A fall in an Icebreaker freezes the player where they stand until it ends; one in a Rainbow
    // Battle only until a teammate frees them or the ice melts.
    // A fall in the Land of Death offers to spend a Saver on the spot, or goes back to the entrance.
    // Anywhere else the revive question waits 30 seconds, then sends the player to the save point.
    // A fall to an enemy in Glacernon costs no dignity and counts toward the faction war; reviving at
    // the save point there means the faction's citadel.
    //
    // Dialog text id depends on level:
    //   - lvl <= 20: ContinueHereFree (570)      — revive in place is free.
    //   - lvl >  20: ContinueHereTenSeeds (571)  — costs 10x Seed of Power.
    [UsedImplicitly]
    public sealed class PlayerRevivalHandler(ISessionRegistry sessionRegistry,
        IMapChangeService mapChangeService, IScriptedInstanceService scriptedInstanceService,
        ILandOfDeathService landOfDeathService, IFactionWarService factionWarService, IQuestService questService,
        IRainbowBattleService rainbowBattleService, IDignityService dignityService, IEquipmentStatsService equipmentStatsService,
        IPlayerRevivalService playerRevivalService, IPenaltyService penaltyService,
        IReputationService reputationService)
    {
        private const int DeathEffect = 4269;

        [UsedImplicitly]
        public async Task Handle(EntityDiedEvent evt)
        {
            if (evt.Victim.VisualType != VisualType.Player) return;
            if (evt.Victim is not PlayerComponentBundle player) return;

            player.Update(static (ref HealthComponent health) =>
            {
                health.IsAlive = false;
                health.Hp = 0;
            });
            player.Mp = 0;

            if (player.MapInstance?.MapInstanceType == MapInstanceType.InstantCombatInstance)
            {
                await LeaveInstantCombatAsync(player);
                return;
            }

            if (player.MapInstance?.MapInstanceType == MapInstanceType.RainbowBattleInstance)
            {
                await rainbowBattleService.PlayerDownAsync(player, evt.Killer);
                return;
            }

            if (player.MapInstance?.MapInstanceType is MapInstanceType.IceBreakerInstance or MapInstanceType.RaidInstance
                or MapInstanceType.TalentArenaMapInstance or MapInstanceType.Act4Instance or MapInstanceType.TimeSpaceInstance)
            {
                if (player.MapInstance is { } room && scriptedInstanceService.GetRun(room.MapInstanceId) is { } run)
                {
                    await run.PlayerDownAsync(player);
                }

                return;
            }

            if (player.MapInstance?.MapInstanceType == MapInstanceType.LodInstance)
            {
                await landOfDeathService.AskReviveAsync(player);
                return;
            }

            if (player.MapInstance?.MapInstanceType == MapInstanceType.ArenaInstance)
            {
                await player.SendPacketAsync(player.GenerateStat());
                await player.SendPacketAsync(new DlgiPacket
                {
                    YesPacket = new RevivalPacket { Type = RevivalType.InArena },
                    NoPacket = new RevivalPacket { Type = RevivalType.AtSavePoint },
                    Question = Game18NConstString.AskRevive,
                });
                return;
            }

            PlayerComponentBundle? factionEnemy = null;
            if (player.MapInstance is { IsAct4: true } && evt.Killer is PlayerComponentBundle enemy
                && enemy.CharacterId != player.CharacterId)
            {
                if (await factionWarService.RecordKillAsync(enemy, player))
                {
                    factionEnemy = enemy;
                }
            }
            else
            {
                await player.LoseDignityAsync(dignityService, player.DeathDignityPenalty(dignityService, equipmentStatsService));
            }

            if (evt.Killer is PlayerComponentBundle killer && killer.CharacterId != player.CharacterId)
            {
                var transfer = player.PvpDeathReputationLoss(reputationService, equipmentStatsService);
                player.Reputation -= transfer;
                await player.SendPacketAsync(player.GenerateSayi(SayColorType.Red, Game18NConstString.ReputationReduced, 4, transfer));
                if (transfer > 0 && await killer.MayGainReputationAsync(penaltyService))
                {
                    await killer.SetReputationAsync(killer.Reputation + transfer);
                }
            }

            await player.SendPacketAsync(player.GenerateStat());
            await player.SendPacketAsync(player.GenerateFd());
            await player.SendPacketAsync(new EffObPacket { EffectId = DeathEffect });

            var question = player.Level > 20
                ? Game18NConstString.ContinueHereTenSeeds
                : Game18NConstString.ContinueHereFree;

            await player.SendPacketAsync(new DlgiPacket
            {
                YesPacket = new RevivalPacket { Type = RevivalType.InPlace },
                NoPacket = new RevivalPacket { Type = RevivalType.AtSavePoint },
                Question = question,
            });
            playerRevivalService.ReviveAtSavePointUnlessAnswered(player);

            // Last, so a failure in the enemy's quests still leaves the victim with the revive dialog.
            if (factionEnemy is { } defeatedBy)
            {
                await questService.OnEnemyPlayerDefeatedAsync(defeatedBy);
            }
        }

        private async Task LeaveInstantCombatAsync(PlayerComponentBundle player)
        {
            if (sessionRegistry.GetSessionByCharacterId(player.CharacterId) is not { } session)
            {
                return;
            }

            await player.SendPacketAsync(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.ReturningToVillageDiedDuringQuickMission,
            });
            await player.SendPacketAsync(new EventPacket { Type = EventPacketType.ClearTimeSpaceUI });
            await player.ReviveAsync(fully: false);
            await mapChangeService.ChangeMapAsync(session, player.MapId, player.MapX, player.MapY);
        }
    }
}

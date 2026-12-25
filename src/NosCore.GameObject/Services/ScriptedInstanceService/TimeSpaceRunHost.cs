//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Algorithm.LevelRequirementService;
using NosCore.Algorithm.LowLevelBoostService;
using NosCore.Algorithm.TimeSpaceExperienceService;
using NosCore.Algorithm.TimeSpacePenaltyService;
using NosCore.Algorithm.TimeSpaceScoreService;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.ActProgressService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.I18N;
using NodaTime;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public sealed class TimeSpaceRunHost(IInventoryService inventoryService, ScriptedInstance entrance, Lazy<IMapChangeService> mapChangeService,
        IGameEventDispatcher gameEvents, ITimeSpacePenaltyService timeSpacePenaltyService,
        ITimeSpaceExperienceService timeSpaceExperienceService, ITimeSpaceScoreService timeSpaceScoreService,
        ILowLevelBoostService lowLevelBoostService, ILevelRequirementService levelRequirementService,
        IExperienceBonusService experienceBonusService, IExperienceProgressionService experienceProgression,
        ITimeSpaceRecordService timeSpaceRecordService, ITimeSpaceClearRewardService clearRewardService,
        IActProgressService actProgressService, Lazy<ITimeSpaceRewardService> chest, IClock clock, ILogger logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : IInstanceRunHost
    {
        private const int DeathEffect = 4269;

        // Checked on the one-second tick, so the question comes 2 to 3 s after the death.
        private static readonly TimeSpan RevivalQuestionDelay = TimeSpan.FromSeconds(2);

        private static readonly EventPacket ClearTimeSpaceWindows = new() { Type = EventPacketType.ClearTimeSpaceUI };

        // A finished run asks no fallen player to continue: they stand up with 1 HP while it waits.
        private static readonly Duration LastRevivalDelay = Duration.FromSeconds(30);

        private static EffObPacket DeathMark => new() { IsVisible = false, EffectId = DeathEffect };

        private HashSet<long>? _firstClears;

        private int _livesLost;
        private readonly HashSet<long> _quitters = [];

        private Instant? _standsUpAt;

        public ScriptedInstance Entrance => entrance;

        // Read once the run is won: the clear is recorded before the reward is drawn.
        public bool IsFirstClearOf(long characterId) => _firstClears?.Contains(characterId) == true;

        // False between the win and its ending, when a chest would open without its special item.
        public bool KnowsFirstClears => _firstClears != null;

        public string Name => $"scripted instance {entrance.ScriptedInstanceId}";

        public short? TimeSpaceId => entrance.Definition?.Id;

        // The window keeps the time-space's lives after a death; what is left is told to the fallen player.
        public int? MissionLives => entrance.Definition?.Lives ?? 0;

        public bool DrawsRoomMap => true;

        public bool LeversTurnBack => true;

        public bool AnnouncesDoors => true;

        public bool AsksToStart => true;

        // Every player after the first gives the monsters half their HP again.
        public int MonsterHp(int hp, int players) => hp + (players - 1) * hp / 2;

        public bool ShowsScore => true;

        public TimeSpan ReturnDelay => TimeSpan.FromSeconds(120);

        public bool FreezesMonstersAtTheEnd => true;

        public int KillPoints(byte monsterLevel, byte killerLevel, int chain) =>
            timeSpaceScoreService.GetKillPoints(monsterLevel, killerLevel, chain);

        // Recorded runs open the doors 1.5 to 2.9 seconds after the last fall.
        public TimeSpan ClearDelay => TimeSpan.FromMilliseconds(1500);

        public bool AnswersOnTheTick => true;

        public int RoomClearedPoints => timeSpaceScoreService.RoomClearedPoints;

        public async Task EndedAsync(ScriptedInstanceRun run, EndStateType state)
        {
            var participants = Participants(run);
            _standsUpAt = clock.GetCurrentInstant() + LastRevivalDelay;
            if (state != EndStateType.Success)
            {
                // Sent to each player, not to the rooms: one walking between two rooms is on neither's channel.
                foreach (var character in participants)
                {
                    await character.SendPacketAsync(new ScoreFailedPacket { EndState = state });
                }

                if (state == EndStateType.LivesExhausted)
                {
                    foreach (var fallen in participants.Where(c => !c.IsAlive))
                    {
                        await fallen.SendPacketAsync(DeathMark);
                    }
                }

                await RaiseFailedAsync(participants);
                return;
            }

            _firstClears = [.. participants.Where(c => !WasClearedBy(c)).Select(c => c.CharacterId)];
            await run.Players().PayBeforeTheyLeaveAsync(winners =>
                winners.ForEveryPlayerAtOnceAsync((_, character) => RewardAsync(run, character)));
        }

        private async Task RewardAsync(ScriptedInstanceRun run, PlayerComponentBundle character)
        {
            // The rate is that of the room they cleared, wherever they go while they are rewarded.
            var rate = character.MapInstance?.XpRate ?? 1;
            await RewardStepAsync(character, c => c.SendPacketAsync(ClearTimeSpaceWindows));
            var experience = run.IsLoserMode ? 0
                : timeSpaceExperienceService.GetExperience(entrance.EffectiveLevelMinimum, run.MonstersKilled);
            var jobExperience = run.IsLoserMode ? 0 : timeSpaceExperienceService.GetJobExperience(run.MonstersKilled);
            if (!run.IsLoserMode && entrance.Definition is { } definition)
            {
                await RewardStepAsync(character, c => clearRewardService.PayReputationAsync(c, definition, LevelPenalty(c)));
                await RewardStepAsync(character, c => c.OnPlayersMapAsync(() => clearRewardService.PayGoldAsync(c, definition, run.MonstersKilled)));
                await RewardStepAsync(character, c => clearRewardService.PayFamilyExperienceAsync(c, definition));
            }

            var points = 0;
            await RewardStepAsync(character, async c => points = await SendScoreAsync(run, c, experience, jobExperience));
            await RewardStepAsync(character, c => AwardExperienceAsync(c, experience, jobExperience, rate));
            await RewardStepAsync(character, TakeStoneAsync);
            await RewardStepAsync(character, c => RecordClearAsync(run, c, points));
        }

        // Each step of a participant's reward stands on its own, so one that fails costs neither the
        // participant's other steps nor the other participants anything. A map change replaces the
        // player's entity, so each step is given the one the player has now.
        private async Task RewardStepAsync(PlayerComponentBundle character, Func<PlayerComponentBundle, Task> step)
        {
            try
            {
                await step(character);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, logLanguage[LogLanguageKey.TIME_SPACE_CLEAR_REWARD_FAILED], Name, character.CharacterId);
            }
        }

        private byte LevelPenalty(PlayerComponentBundle character) =>
            timeSpacePenaltyService.GetPointPenalty(character.Level, entrance.EffectiveLevelMinimum);

        private async Task<int> SendScoreAsync(ScriptedInstanceRun run, PlayerComponentBundle character, int experience, int jobExperience)
        {
            var penalty = LevelPenalty(character);
            if (penalty > 0)
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow,
                    Game18NConstString.PointsReducedLevelPenalty, 4, penalty));
            }

            var perfect = Perfect(run);
            var total = timeSpaceScoreService.GetClearPoints(run.ScoreOf(character.CharacterId), perfect[0], perfect[1], perfect[2],
                run.PercentOfClockLeft);
            var points = timeSpacePenaltyService.GetPointsAfterPenalty(total, penalty);
            await character.SendPacketsAsync([
                Score(run, character, points, experience, jobExperience),
                actProgressService.GenerateRsfi(Cleared(character)),
                run.GenerateRoomMapWindow(RsfmPacketType.Cleared)
            ]);
            if (entrance.Definition is { } definition
                && await timeSpaceRecordService.TryBreakAsync(definition.Id, character.CharacterId, points))
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.BrokeRecordScore));
            }

            return points;
        }

        // A category the run had none of is not marked perfect.
        private static List<bool> Perfect(ScriptedInstanceRun run) =>
        [
            run.MonstersSummoned > 0 && run.EveryRoomCleared,
            run.RoomsVisited >= run.Rooms.Count,
            run.NpcsSummoned > 0 && run.NpcsLost == 0
        ];

        private bool WasClearedBy(PlayerComponentBundle character) =>
            entrance.Definition is { } definition && character.CompletedTimeSpaces?.Contains(definition.Id) == true;

        // The progress shown with the score already counts this clear, which is recorded after it.
        private IReadOnlySet<short>? Cleared(PlayerComponentBundle character) =>
            entrance.Definition is { } definition
                ? (character.CompletedTimeSpaces ?? ImmutableHashSet<short>.Empty).Add(definition.Id)
                : character.CompletedTimeSpaces;

        private Task TakeStoneAsync(PlayerComponentBundle character) =>
            entrance.Definition != null && entrance.StoneVNum is { } stone
                ? character.SendPacketsAsync(inventoryService.RemoveItemAmountByVNum(character, stone, 1))
                : Task.CompletedTask;

        private Task RecordClearAsync(ScriptedInstanceRun run, PlayerComponentBundle character, int points) =>
            entrance.Definition is { } definition
                ? gameEvents.RaiseAsync(new ScriptedInstanceSucceededEvent(character, entrance.Type, definition.Id, points, run.IsLoserMode))
                : Task.CompletedTask;

        // Read before the succeeded event records this clear, so a first clear still reads as one.
        private ScorePacket Score(ScriptedInstanceRun run, PlayerComponentBundle character, int points,
            int experience, int jobExperience) => new()
        {
            Points = points,
            Experience = experience,
            JobExperience = jobExperience,
            Gold = run.IsLoserMode ? 0 : (int)Math.Min(entrance.Definition?.GoldFor(run.MonstersKilled) ?? 0, int.MaxValue),
            DrawRewardCount = run.IsLoserMode ? (byte)0 : (byte)(entrance.Definition?.DrawItems.Count ?? 0),
            MonstersKilled = run.IsLoserMode ? (short)0 : (short)run.MonstersKilled,
            RoomsExplored = (short)run.RoomsVisited,
            NpcsLeft = (short)(run.NpcsSummoned - run.NpcsLost),
            Perfect = Perfect(run),
            ClearType = run.IsLoserMode ? TimeSpaceClearType.LoserMode
                : WasClearedBy(character) ? TimeSpaceClearType.ClearedBefore : TimeSpaceClearType.FirstClear,
            // Captured runs carry 1 up to level 32 and 15 from level 76 on, whatever the time-space or
            // clear type. No capture lies between, so where it changes from 1 to 15 is not known.
            Unknown = character.Level <= 32 ? (byte)1 : (byte)15
        };

        // The score shows the base values; the rate, low-level boost and bonuses apply only to what is gained.
        private Task AwardExperienceAsync(PlayerComponentBundle character, int experience, int jobExperience, int rate) =>
            character.OnPlayersMapAsync(() => AddExperienceAsync(character, experience, jobExperience, rate));

        private Task AddExperienceAsync(PlayerComponentBundle character, int experience, int jobExperience, int rate)
        {
            var bonus = experienceBonusService.GetBonus(character);
            return experienceProgression.AddExperienceAsync(character,
                bonus.ApplyToExperience((long)experience * lowLevelBoostService.GetExperienceBoost(character.Level) * rate),
                bonus.ApplyToJobExperience((long)jobExperience * lowLevelBoostService.GetJobExperienceBoost(character.Level) * rate),
                0, 0, 0);
        }

        // Taken before any await, so a player leaving mid-loop does not cut the others' events short.
        private static List<PlayerComponentBundle> Participants(ScriptedInstanceRun run) =>
            [.. run.Players().Where(s => s.HasPlayerEntity).Select(s => s.Character)];

        private async Task RaiseFailedAsync(List<PlayerComponentBundle> participants)
        {
            if (entrance.Definition is not { } definition)
            {
                return;
            }

            foreach (var character in participants.Where(c => !_quitters.Contains(c.CharacterId)))
            {
                await gameEvents.RaiseAsync(new TimeSpaceFailedEvent(character, definition.Id));
            }
        }

        public async Task HudTickAsync(ScriptedInstanceRun run)
        {
            if (_standsUpAt is not { } due || clock.GetCurrentInstant() < due)
            {
                return;
            }

            foreach (var character in Participants(run).Where(c => !c.IsAlive))
            {
                await character.ReviveInPlaceAsync(percent: 0);
            }
        }

        // A reward the player has not drawn yet is handed over on the way out.
        public async Task ReturnAsync(ClientSession session)
        {
            await RewardStepAsync(session.Character, _ => chest.Value.OpenChestAsync(session));
            await session.SendPacketAsync(ClearTimeSpaceWindows);
            await mapChangeService.Value.BringHomeAsync(session);
        }

        // Lives are shared by the whole run, and the death that uses the last one fails it. False then.
        public bool LoseLife(ScriptedInstanceRun run)
        {
            if (TakeLife())
            {
                return true;
            }

            run.RunOutOfLives();
            return false;
        }

        // Whoever leaves a started run takes one of its lives along. That is no failure of theirs, even when it ends the run.
        public void GiveUp(ScriptedInstanceRun run, PlayerComponentBundle quitter)
        {
            _quitters.Add(quitter.CharacterId);
            if (!TakeLife())
            {
                run.MemberGaveUp();
            }
        }

        private bool TakeLife() => ++_livesLost < (entrance.Definition?.Lives ?? 0);

        // A death goes: the emptied bars, the player's running score back to 0 for the room, the revivals left,
        // the death effect, and the revival question once the body has lain for a couple of seconds.
        public async Task PlayerDownAsync(ScriptedInstanceRun run, PlayerComponentBundle player)
        {
            if (!LoseLife(run))
            {
                return;
            }

            await player.SendPacketAsync(player.GenerateStat());
            await run.ResetScoreAsync(player);
            await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.YouCanBeRevivedMoreTime,
                4, (entrance.Definition?.Lives ?? 0) - _livesLost));
            await player.SendPacketAsync(DeathMark);
            run.SendLater(RevivalQuestionDelay, () => AskToContinueAsync(run, player));
        }

        // Both answers carry the same revival: the run brings the player back where they fell.
        // Traces show one question at levels 14 to 19 and the other at 76; that they part where the open world does is assumed.
        private Task AskToContinueAsync(ScriptedInstanceRun run, PlayerComponentBundle player) =>
            !run.IsDown(player.CharacterId)
                ? Task.CompletedTask
                : player.SendPacketAsync(new DlgiPacket
                {
                    YesPacket = new RevivalPacket { Type = RevivalType.AtSavePoint },
                    NoPacket = new RevivalPacket { Type = RevivalType.AtSavePoint },
                    Question = levelRequirementService.RevivesForFree(player.Level)
                        ? Game18NConstString.MissionContinueLessThanLevel10
                        : Game18NConstString.MissionContinueHalfHpMp,
                });

        public async Task RevivalAnsweredAsync(ScriptedInstanceRun run, PlayerComponentBundle player, RevivalType answer)
        {
            run.StoodUp(player.CharacterId);
            await player.ReviveInPlaceAsync(percent: 50, livesLeft: (entrance.Definition?.Lives ?? 0) - _livesLost);
        }
    }
}

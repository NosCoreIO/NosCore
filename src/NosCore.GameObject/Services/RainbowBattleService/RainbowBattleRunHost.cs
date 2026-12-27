//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.RainbowBattle;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static NosCore.GameObject.Services.RainbowBattleService.RainbowBattleRules;

namespace NosCore.GameObject.Services.RainbowBattleService
{
    // One battle's teams, crystals and score. Every hook runs on the run's own queue, one at a time.
    public sealed class RainbowBattleRunHost(ScriptedInstanceDefinition definition, ISessionRegistry sessionRegistry,
        IMapChangeService mapChangeService, IItemDeliveryService itemDelivery, IItemGenerationService itemGenerationService,
        IPenaltyService penaltyService, IRandomProvider random, IClock clock, Wolverine.IMessageBus messageBus) : IInstanceRunHost
    {
        private readonly Dictionary<RainbowBattleTeamType, List<long>> _members = new()
        {
            [RainbowBattleTeamType.Red] = [],
            [RainbowBattleTeamType.Blue] = [],
        };

        private readonly Dictionary<RainbowBattleTeamType, int> _points = new()
        {
            [RainbowBattleTeamType.Red] = 0,
            [RainbowBattleTeamType.Blue] = 0,
        };

        private readonly Dictionary<long, Crystal> _crystals = [];

        private readonly FallPlayback _falls = new(clock);
        private Instant? _scoresAt;

        public string Name => definition.Title ?? RainbowBattleService.Script;

        public bool StartsOnFirstEntry => false;

        public void Join(long characterId, RainbowBattleTeamType team) => _members[team].Add(characterId);

        public void Withdraw(long characterId, RainbowBattleTeamType team) => _members[team].Remove(characterId);

        public bool CanCapture(long crystalId, RainbowBattleTeamType team) =>
            _crystals.TryGetValue(crystalId, out var crystal) && crystal.Holder != team;

        public (short X, short Y) BaseCell(MapInstance room, RainbowBattleTeamType team)
        {
            var index = team == RainbowBattleTeamType.Red ? 0 : 1;
            if (index >= definition.Bases.Count)
            {
                return room.Map.RandomWalkableCell(random, 100) ?? (0, 0);
            }

            var (from, to) = (definition.Bases[index].From, definition.Bases[index].To);
            return room.Map.RandomWalkableCell(random, Math.Min(from.X, to.X), Math.Min(from.Y, to.Y),
                    (short)(Math.Abs(to.X - from.X) + 1), (short)(Math.Abs(to.Y - from.Y) + 1))
                ?? (from.X, from.Y);
        }

        public async Task WelcomeAsync(PlayerComponentBundle player, RainbowBattleTeamType team)
        {
            await player.SendPacketAsync(new FbtWindowPacket { IsInBattle = true });
            await player.SendPacketAsync(new FbtMembersPacket { CharacterIds = [.. _members[team]] });
            await player.SendPacketAsync(MemberList(team));
            await player.SendPacketAsync(Scores(team));
            await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, team == RainbowBattleTeamType.Red
                ? Game18NConstString.InRedTeam
                : Game18NConstString.InBlueTeam));
        }

        public async Task NpcPlacedAsync(ScriptedInstanceRun run, MapInstance room, NpcComponentBundle npc)
        {
            if (SizeOf(npc.NpcMonster.Role) is not { } size)
            {
                return;
            }

            _crystals[npc.VisualId] = new Crystal(npc.VNum, size);
            await room.SendPacketAsync(new FbtCrystalPacket
            {
                NpcId = npc.VisualId,
                Size = size,
                Team = RainbowBattleTeamType.None,
            });
        }

        public Task CountdownAsync(ScriptedInstanceRun run, MapInstance room, TimeSpan length) =>
            room.SendPacketAsync(new FbtClockPacket { Mode = FbtClockMode.Start, Seconds = (int)length.TotalSeconds });

        public async Task CaptureAsync(ScriptedInstanceRun run, PlayerComponentBundle player, NpcComponentBundle npc)
        {
            if (player.RainbowBattleTeam is not { } team || player.RainbowBattleThawsAt != null
                || !_crystals.TryGetValue(npc.VisualId, out var crystal) || crystal.Holder == team)
            {
                return;
            }

            var lostBy = crystal.Holder;
            crystal.Holder = team;
            await run.BroadcastAsync(new FbtCrystalPacket { NpcId = npc.VisualId, Size = crystal.Size, Team = team });
            var opponent = Opponent(team);
            await SendAsync(opponent, I18NPackets.Msgi(MessageType.Default, lostBy == opponent ? Game18NConstString.FlagCapturedByEnemies : Game18NConstString.EnemyHasCapturedTheFlagX,
                8, crystal.VNum));
            await SendScoresAsync();
        }

        public async Task RescueAsync(ScriptedInstanceRun run, PlayerComponentBundle rescuer, PlayerComponentBundle frozen)
        {
            if (rescuer.RainbowBattleTeam is not { } team || rescuer.RainbowBattleThawsAt != null
                || frozen.RainbowBattleTeam != team || frozen.RainbowBattleThawsAt == null)
            {
                return;
            }

            await ThawAsync(run, frozen, toBase: false);
            await run.BroadcastAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.PlayerFreedPlayerXFromTheIce,
                2, rescuer.Name, frozen.Name));
        }

        public async Task DefeatedAsync(ScriptedInstanceRun run, PlayerComponentBundle winner)
        {
            if (winner.RainbowBattleTeam is not { } team)
            {
                return;
            }

            winner.RainbowBattleKills++;
            await run.BroadcastAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.AmoutOfPlayersDefeatedByPlayerX,
                3, winner.Name, winner.RainbowBattleKills));
            await SendAsync(team, MemberList(team));
        }

        public async Task PlayerDownAsync(ScriptedInstanceRun run, PlayerComponentBundle player)
        {
            await player.OnMapAsync(() =>
            {
                player.StandUp(player.MaxHp, player.MaxMp);
                player.NoMove = true;
                player.NoAttack = true;
                player.RainbowBattleThawsAt = clock.GetCurrentInstant().Plus(Duration.FromTimeSpan(FrozenTime));
                return Task.CompletedTask;
            });
            if (player.MapInstance is { } room)
            {
                _falls.Start(player);
                await room.SendPacketAsync(player.GenerateEff(IceBreakerService.IceBreakerService.FrozenEffect));
            }

            await player.SendPacketAsync(player.GenerateStat());
            await player.SendPacketAsync(player.GenerateCond());
            await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.IceEffect, 4, (int)FrozenTime.TotalSeconds));
        }

        public async Task TickAsync(ScriptedInstanceRun run)
        {
            await _falls.ShowStandingUpAsync(run);
            var now = clock.GetCurrentInstant();
            await run.Players().ForEachPlayerAsync(async (_, player) =>
            {
                if (player.RainbowBattleThawsAt is not { } thawsAt)
                {
                    return;
                }

                if (now >= thawsAt)
                {
                    await ThawAsync(run, player, toBase: true);
                }
                else
                {
                    await run.BroadcastAsync(player.GenerateEff(IceBreakerService.IceBreakerService.FrozenEffect));
                }
            });

            _scoresAt ??= now.Plus(Duration.FromTimeSpan(ScoringInterval));
            if (now >= _scoresAt)
            {
                _scoresAt = _scoresAt.Value.Plus(Duration.FromTimeSpan(ScoringInterval));
                await ScoreAsync(run);
            }

            foreach (var team in _members.Keys)
            {
                await SendAsync(team, new FbtHealthPacket
                {
                    Members = Players(team).Select(p => (FbtHealthSubPacket?)new FbtHealthSubPacket
                    {
                        CharacterId = p.CharacterId,
                        HpPercentage = p.MaxHp == 0 ? 0 : (int)(p.Hp * 100L / p.MaxHp),
                        MpPercentage = p.MaxMp == 0 ? 0 : (int)(p.Mp * 100L / p.MaxMp),
                    }).ToList(),
                });
            }
        }

        public async Task EndedAsync(ScriptedInstanceRun run, EndStateType state)
        {
            await run.BroadcastAsync(new FbtClockPacket { Mode = FbtClockMode.Hide });
            if (state != EndStateType.Success)
            {
                return;
            }

            var red = _points[RainbowBattleTeamType.Red];
            var blue = _points[RainbowBattleTeamType.Blue];
            RainbowBattleTeamType? winner = red == blue ? null
                : red > blue ? RainbowBattleTeamType.Red : RainbowBattleTeamType.Blue;
            await run.BroadcastAsync(I18NPackets.Msgi(MessageType.Default, winner switch
            {
                RainbowBattleTeamType.Red => Game18NConstString.RedTeamWon,
                RainbowBattleTeamType.Blue => Game18NConstString.BlueTeamWon,
                _ => Game18NConstString.Draw,
            }));
            var finishers = new List<(long? FamilyId, long CharacterId, RainbowBattleTeamType Team)>();
            var paying = run.Players().PayBeforeTheyLeaveAsync(players => players.ForEachPlayerAsync(async (_, player) =>
            {
                if (player.RainbowBattleTeam is not { } team)
                {
                    return;
                }

                // Coins should go only to players with enough activity points, but that threshold
                // is unknown, so every finisher is rewarded.
                finishers.Add((player.Family?.FamilyId, player.CharacterId, team));
                var won = winner == team;
                if (winner != null)
                {
                    await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, won ? Game18NConstString.WonRainbowBattle : Game18NConstString.LostRainbowBattle));
                }

                foreach (var gift in won ? definition.GiftItems : definition.ConsolationItems)
                {
                    await itemDelivery.GiveAsync(player, itemGenerationService.Create(gift.VNum, gift.Amount));
                }

                await player.GainReputationAsync(penaltyService, won ? definition.Reputation : definition.ConsolationReputation);
            }));

            await Task.WhenAny(paying);
            await messageBus.PublishAsync(new RainbowBattleEndedEvent(Finishers(finishers, winner)));
            await paying;
        }

        public async Task PlayerLeftAsync(ScriptedInstanceRun run, long characterId)
        {
            foreach (var (team, members) in _members)
            {
                if (members.Remove(characterId))
                {
                    await SendAsync(team, new FbtMembersPacket { CharacterIds = [.. members] });
                    await SendAsync(team, MemberList(team));
                    await SendScoresAsync();
                }
            }

            var stillFalling = _falls.Interrupt(characterId);

            // Whoever is taken elsewhere without being sent back would stay on the team, or frozen.
            if (sessionRegistry.GetSessionByCharacterId(characterId) is { HasPlayerEntity: true, IsClosing: false } session
                && session.Character.RainbowBattleTeam != null)
            {
                await LeaveTeamAsync(session.Character);
                if (stillFalling)
                {
                    await session.Character.SendPacketAsync(session.Character.GenerateRevive());
                }
            }
        }

        public Task ReturnAsync(ClientSession session) => _falls.TakeHomeAsync(session, async () =>
        {
            var player = session.Character;
            await LeaveTeamAsync(player);
            await mapChangeService.ChangeMapAsync(session, player.MapId, player.MapX, player.MapY);
        });

        private static async Task LeaveTeamAsync(PlayerComponentBundle player)
        {
            await player.OnMapAsync(() =>
            {
                player.RainbowBattleTeam = null;
                player.RainbowBattleThawsAt = null;
                player.RainbowBattleKills = 0;
                player.NoMove = false;
                player.NoAttack = false;
                return Task.CompletedTask;
            });
            if (!player.IsAlive)
            {
                await player.ReviveAsync(fully: true);
            }

            await player.SendPacketAsync(player.GenerateCond());
            await player.SendPacketAsync(new FbtWindowPacket { IsInBattle = false });
            await player.SendPacketAsync(new FbtLeavePacket());
        }

        private async Task ScoreAsync(ScriptedInstanceRun run)
        {
            foreach (var team in _members.Keys)
            {
                var earned = _crystals.Values.Where(c => c.Holder == team).Sum(c => PointsOf(c.Size));
                if (earned == 0)
                {
                    continue;
                }

                _points[team] += earned;
                await run.BroadcastAsync(I18NPackets.Msgi(MessageType.Default, team == RainbowBattleTeamType.Red ? Game18NConstString.RedEarnedPoints : Game18NConstString.BlueEarnedPoints,
                    4, earned));
            }

            await SendScoresAsync();
        }

        private async Task ThawAsync(ScriptedInstanceRun run, PlayerComponentBundle player, bool toBase)
        {
            run.StoodUp(player.CharacterId);
            await player.OnMapAsync(() =>
            {
                player.RainbowBattleThawsAt = null;
                player.NoMove = false;
                player.NoAttack = false;
                return Task.CompletedTask;
            });
            if (toBase && player.MapInstance is { } room && player.RainbowBattleTeam is { } team)
            {
                var (x, y) = BaseCell(room, team);
                await player.TeleportAsync(x, y);
            }

            await player.SendPacketAsync(player.GenerateCond());
        }

        private Task SendScoresAsync() =>
            Task.WhenAll(_members.Keys.Select(team => SendAsync(team, Scores(team))));

        private FbsPacket Scores(RainbowBattleTeamType team)
        {
            var held = _crystals.Values.Where(c => c.Holder == team).ToList();
            // The client never reads the team name, but ignores the packet unless the field is there.
            return new FbsPacket
            {
                TeamId = (byte)team,
                TeamCount = Players(team).Count(),
                RedPoints = _points[RainbowBattleTeamType.Red],
                BluePoints = _points[RainbowBattleTeamType.Blue],
                SmallFlags = held.Count(c => c.Size == RainbowCrystalSize.Small),
                MediumFlags = held.Count(c => c.Size == RainbowCrystalSize.Medium),
                BigFlags = held.Count(c => c.Size == RainbowCrystalSize.Large),
            };
        }

        private FblstPacket MemberList(RainbowBattleTeamType team) => new()
        {
            Members = Players(team).Select(p => (FblstSubPacket?)new FblstSubPacket
            {
                Level = p.Level,
                Morph = p.UseSp ? p.Morph : null,
                Class = p.Class,
                Kills = p.RainbowBattleKills,
                Name = p.Name,
                Gender = p.Gender,
                CharacterId = p.CharacterId,
                HeroLevel = p.HeroLevel,
            }).ToList(),
        };

        private IEnumerable<PlayerComponentBundle> Players(RainbowBattleTeamType team) =>
            _members[team]
                .Select(sessionRegistry.GetSessionByCharacterId)
                .OfType<ClientSession>()
                .WherePlayer(p => p.RainbowBattleTeam == team)
                .Characters();

        private Task SendAsync(RainbowBattleTeamType team, NosCore.Packets.Interfaces.IPacket packet) =>
            Players(team).ForEachPlayerAsync(player => player.SendPacketAsync(packet));

        private static RainbowBattleTeamType Opponent(RainbowBattleTeamType team) =>
            team == RainbowBattleTeamType.Red ? RainbowBattleTeamType.Blue : RainbowBattleTeamType.Red;

        private sealed class Crystal(short vNum, RainbowCrystalSize size)
        {
            public short VNum { get; } = vNum;

            public RainbowCrystalSize Size { get; } = size;

            public RainbowBattleTeamType Holder { get; set; } = RainbowBattleTeamType.None;
        }
    }
}

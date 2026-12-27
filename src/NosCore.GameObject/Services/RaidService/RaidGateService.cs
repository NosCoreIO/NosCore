//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static NosCore.GameObject.Services.RaidService.RaidPackets;

namespace NosCore.GameObject.Services.RaidService
{
    // The raid's gate, where the leader takes the team in.
    public interface IRaidGateService
    {
        // False when the player is not standing on a raid gate.
        Task<bool> UseGateAsync(ClientSession session);

        Task StartAsync(ClientSession leader);
    }

    public sealed class RaidGateService(IScriptedInstanceService scriptedInstanceService, IMapChangeService mapChangeService,
            IRaidTeamBroadcastService teamBroadcast, IRaidRunHostProvider raidRunHosts, IRaidWinService raidWins)
        : IRaidGateService
    {
        // Stepping on the gate asks the leader whether to open the raid, and the answer sends mkraid.
        public async Task<bool> UseGateAsync(ClientSession session)
        {
            var character = session.Character;
            if (Gate(character) is not { } gate)
            {
                return false;
            }

            var team = character.Group;
            if (team.Raid == null)
            {
                await SayAsync(session, Game18NConstString.CreateTeamFirst);
            }
            else if (team.Raid.ScriptedInstanceId != gate.ScriptedInstanceId)
            {
                await SayAsync(session, Game18NConstString.RaidDoNotMatchSeal);
            }
            else if (team.LeaderId != character.CharacterId)
            {
                await SayAsync(session, Game18NConstString.LeaderMustLeadRaid);
            }
            else
            {
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = new MkRaidPacket(),
                    Question = Game18NConstString.AskCreateRaidMap
                });
            }

            return true;
        }

        // In a bubble over the player's own head.
        private static Task SayAsync(ClientSession session, Game18NConstString refusal) =>
            session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.BubbleOnly, refusal));

        private ScriptedInstance? Gate(PlayerComponentBundle character) =>
            character.MapInstance.Kind.IsOpenWorld
            && scriptedInstanceService.GetNear(character.MapInstance.Map.MapId, character.PositionX, character.PositionY) is
                { Type: ScriptedInstanceType.Raid } gate
                ? gate
                : null;

        public async Task StartAsync(ClientSession leader)
        {
            var team = leader.Character.Group;
            var raid = team.Raid;
            if (raid?.Definition is not { } definition || team.LeaderId != leader.Character.CharacterId)
            {
                return;
            }

            if (StartRefusal(team, leader, raid, definition) is { } early)
            {
                await MessageAsync(leader, early);
                return;
            }

            if (definition.RequiredWorn is { } worn
                && teamBroadcast.Members(team).WherePlayer(p => RaidRules.WornRefusal(raid, p) != null).ToList() is { Count: > 0 } unequipped)
            {
                await unequipped.ForEachPlayerAsync((member, _) =>
                    MessageAsync(member, worn.Refusal));

                return;
            }

            if (await raidWins.RefuseSpentMembersAsync(teamBroadcast.Members(team).ToList(), definition))
            {
                return;
            }

            var host = raidRunHosts.For(team, raid);
            var run = raid.Logic is { } logic
                ? await scriptedInstanceService.InstantiateAsync(logic, MapInstanceType.RaidInstance, host)
                : null;
            if (run == null)
            {
                await MessageAsync(leader, Game18NConstString.RaidDoesNotExist);
                return;
            }

            // The roster may have changed while the rooms were built, so it is checked again and
            // fixed in the same step that marks the team as started.
            List<ClientSession>? members = null;
            Game18NConstString? refusal;
            using (await Group.MembershipLock.AcquireAsync())
            {
                refusal = StartRefusal(team, leader, raid, definition);
                if (refusal == null)
                {
                    team.RaidRun = run;
                    members = teamBroadcast.Members(team).ToList();
                    host.Begin(members);
                }
            }

            if (members == null)
            {
                await scriptedInstanceService.DisposeIfEmptyAsync(run);
                await MessageAsync(leader, refusal ?? Game18NConstString.RaidDoesNotExist);
                return;
            }

            // The run only brings back those who fall inside it. Done before anyone moves, while the whole team is on this map.
            await members.ForEachPlayerAsync(async (_, player) =>
            {
                if (!player.IsAlive)
                {
                    await player.ReviveAsync(fully: false);
                }
            });

            // The gate is where the leader comes back out; the members it takes along come back to where they stood.
            var gate = new HomeCell(raid.MapId, raid.PositionX, raid.PositionY);
            var firstRoom = run.Rooms[definition.Rooms[0].Key];
            var entered = 0;
            await run.EnterAndStartAsync(members, async (session, player) =>
            {
                // An Act 6 raid closes its team window before the member is moved; the others close it on arrival.
                if (definition.IsAct6)
                {
                    await session.SendPacketAsync(TeamState(raid, InTeam, 0));
                }

                var start = definition.StartOf(entered++);
                await (session == leader
                    ? mapChangeService.EnterInstanceAsync(session, firstRoom, start.X, start.Y, gate)
                    : mapChangeService.ChangeMapInstanceAsync(session, firstRoom, start.X, start.Y));
                await raidWins.TellWinsLeftAsync(player, definition, SayColorType.Red);
            });
        }

        private Game18NConstString? StartRefusal(Group team, ClientSession leader, ScriptedInstance raid, ScriptedInstanceDefinition definition)
        {
            if (team.RaidRun != null)
            {
                return Game18NConstString.RaidAlreadyStarted;
            }

            if (!ReferenceEquals(leader.Character.Group, team) || team.LeaderId != leader.Character.CharacterId)
            {
                return Game18NConstString.RaidDoesNotExist;
            }

            if (Gate(leader.Character)?.ScriptedInstanceId != raid.ScriptedInstanceId)
            {
                return Game18NConstString.RaidDoNotMatchSeal;
            }

            var members = teamBroadcast.Members(team).ToList();
            if (members.Count < definition.TeamSizeMinimum)
            {
                return Game18NConstString.TooFewRaidMember;
            }

            var leaderMap = leader.Character.MapInstance.MapInstanceId;
            if (members.WherePlayer(p => p.MapInstance.MapInstanceId == leaderMap).Count() != team.Count)
            {
                return Game18NConstString.AllRaidMembersShouldBeOn;
            }

            return members.WherePlayer(p => p.Level >= raid.EffectiveLevelMinimum).Count() != members.Count
                ? Game18NConstString.LevelDoesNotMatch
                : null;
        }
    }
}

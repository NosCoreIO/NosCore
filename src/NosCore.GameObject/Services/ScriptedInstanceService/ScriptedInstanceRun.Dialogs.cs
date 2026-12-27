//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Skills;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Dialogs;
using NosCore.Instances.Abstractions;
using NosCore.Core.I18N;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // Dialog and objective state the verbs work on, closing dialogs, companions and the mission window.
    public partial class ScriptedInstanceRun
    {
        public void Say(int room, short vNum, Game18NConstString line) => Do(new SayVerb(room, vNum, line));

        public void Cast(int room, short vNum, short skill) => Do(new CastVerb(room, vNum, skill));

        public void Jump(int room, short vNum, Spot to, short skill) => Do(new JumpVerb(room, vNum, to, skill));

        public void Leap(int room, short vNum, short skill) => Do(new LeapVerb(room, vNum, skill));

        public void MarkLanding(int room, short vNum, short effect) => Do(new MarkLandingVerb(room, vNum, effect));

        public void Land(int room, short vNum) => Do(new LandVerb(room, vNum));

        public Task DialogClosedAsync(long characterId) => RunAsync(() => CloseDialogAsync(characterId));

        private async Task CloseDialogAsync(long characterId)
        {
            if (IsOver || !_openDialogs.Remove(characterId, out var closed))
            {
                return;
            }

            if (_openDialogs.Count == 0)
            {
                ResumeClock();
            }

            if (!_closedDialogs.Add(closed))
            {
                return;
            }

            Advance(ObjectiveKind.Conversation, (short)closed.Dialog);

            if (_roomDialogs.TryGetValue(closed.Room, out var shown) && shown == closed.Dialog)
            {
                _roomDialogs.Remove(closed.Room);
            }

            var closedRoom = _rooms[closed.Room];
            closedRoom.OnlyPlayersAct = false;
            _pending.Add(() => OnRoom(closedRoom, async () =>
            {
                foreach (var monster in closedRoom.EnumerateMonsters())
                {
                    if (monster.Dialog != closed.Dialog)
                    {
                        continue;
                    }

                    // A client only attacks a monster whose last appearance carried no talk.
                    monster.Dialog = null;
                    await closedRoom.SendPacketAsync(monster.GenerateIn());
                }
            }));

            await AnswerAsync(async () =>
            {
                await CallScriptAsync(run => _script.OnDialogClosed(run, closed.Room, closed.Dialog));
                if (!IsOver && !_roomDialogs.ContainsKey(closed.Room)
                    && _heldClears.Remove(closed.Room)
                    && (_lockers.ContainsKey(closed.Room) || _aliveByRoom.GetValueOrDefault(closed.Room) == 0))
                {
                    await RoomClearedAsync(closed.Room, _roomClocks.ContainsKey(closed.Room));
                }
            });
        }

        // A talk can offer to take an NPC of the player's room along as a partner. The client closes
        // the talk on that answer without sending the usual close, so the answer closes it here.
        public Task CompanionAnsweredAsync(PlayerComponentBundle player, short vNum,
            Func<NpcComponentBundle, Task<bool>> join)
        {
            var characterId = player.CharacterId;
            var mapInstanceId = player.MapInstance.MapInstanceId;
            return RunAsync(async () =>
            {
                if (IsOver || RoomOf(mapInstanceId) is not { } room
                    || !_openDialogs.TryGetValue(characterId, out var open) || open.Room != room)
                {
                    return;
                }

                var mapInstance = _rooms[room];
                if (mapInstance.FindNpc(npc => npc.VNum == vNum && npc.IsAlive
                        && (npc.LeaderId == 0 || npc.LeaderId == characterId)) is not { } companion)
                {
                    return;
                }

                var companionId = (int)companion.VisualId;
                _pending.Add(() => OnRoom(mapInstance, async () =>
                {
                    if (mapInstance.GetNpcById(companionId) is not { IsAlive: true } stillThere || stillThere.VNum != vNum
                        || !await join(stillThere) || !mapInstance.RemoveNpc(stillThere))
                    {
                        return;
                    }

                    _escorts.Remove((mapInstance, companionId));
                    await mapInstance.SendPacketAsync(new OutPacket { VisualType = VisualType.Npc, VisualId = companionId });
                }));
                await CloseDialogAsync(characterId);
            });
        }

        public void Dialog(int room, int dialog, bool standStill = false) => Do(new DialogVerb(room, dialog, standStill));

        internal bool IsDialogClosed(int room, int dialog) => _closedDialogs.Contains((room, dialog));

        // The room's talk stays open until someone closes it, unless it was closed before.
        internal void HoldRoomDialog(int room, int dialog)
        {
            if (!IsDialogClosed(room, dialog))
            {
                _roomDialogs[room] = dialog;
            }
        }

        internal Task ShowDialogAsync(PlayerComponentBundle player, int room, int dialog)
        {
            _openDialogs[player.CharacterId] = (room, dialog);
            return player.SendPacketAsync(new NpcReqPacket
            {
                Type = VisualType.Player,
                TargetId = player.CharacterId,
                Data = dialog
            });
        }

        public void ShowCountdown(int room, TimeSpan length) => Do(new ShowCountdownVerb(room, length));

        // Work a host starts from a script verb; it runs once the script's step has returned.
        public void Queue(Func<Task> work) => _pending.Add(work);

        public void Message(Game18NConstString message) => Do(new ClientMessageVerb(null, message));

        public void Message(Game18NConstString message, long value) => Do(new ClientMessageVerb(null, message, value));

        public void Message(LanguageKey message, params object[] arguments) => Do(new TextMessageVerb(null, message, arguments));

        public void Message(int room, Game18NConstString message) => Do(new ClientMessageVerb(room, message));

        public void Announce(int room, Game18NConstString message) => Do(new AnnounceVerb(room, message));

        // Several doors opened in an empty room are told once.
        internal async Task AnnounceAsync(MapInstance room, Game18NConstString message)
        {
            if (PlayersOf(room).Any())
            {
                await room.SendPacketAsync(Line(message));
                return;
            }

            var held = _heldLines.GetOrAdd(room, _ => []);
            if (!held.Contains(message))
            {
                held.Add(message);
            }
        }

        private async Task AnnounceHeldLinesAsync(MapInstance room)
        {
            if (!_heldLines.TryRemove(room, out var held))
            {
                return;
            }

            foreach (var message in held)
            {
                await room.SendPacketAsync(Line(message));
            }
        }

        // Every recorded run shows a cleared stage as a notification and its other lines plainly.
        internal static MsgiPacket Line(Game18NConstString message) => I18NPackets.Msgi(
            message == Game18NConstString.QuickMissionComplete ? MessageType.Notification : MessageType.Default, message);

        public void Message(int room, LanguageKey message, params object[] arguments) => Do(new TextMessageVerb(room, message, arguments));

        public void Objective(int room, LanguageKey objective) => Do(new ObjectiveVerb(room, objective));

        public void Objective(int room) => Do(new ObjectiveVerb(room, null));

        internal Dictionary<int, LanguageKey> RoomObjectives => _roomObjectives;

        internal IGameLanguageLocalizer GameLanguage => _gameLanguage;

        internal void StartMission(int room, Func<ClientSession, Task> showObjective) =>
            QueueForEach(room, session => StartMissionAsync(session, showObjective));

        private void QueueForEach(int room, Func<ClientSession, Task> serve)
        {
            foreach (var session in SessionsIn(room))
            {
                _pending.Add(() => new[] { session }.ForEachPlayerAsync((inside, _) => serve(inside)));
            }
        }

        private async Task StartMissionAsync(ClientSession session, Func<ClientSession, Task> showObjective)
        {
            await showObjective(session);
            await session.SendPacketAsync(new RsfmPacket
            {
                TimeSpaceId = _script.Definition.Id, Type = RsfmPacketType.RoomMissionStarted, Width = 0, Height = 0
            });
        }

        internal IEnumerable<ClientSession> SessionsIn(int room) =>
            _sessionRegistry.GetClientSessionsByMapInstance(_rooms[room].MapInstanceId).Where(s => s.HasPlayerEntity).ToList();

        internal Task ShowObjectiveAsync(ClientSession session, LanguageKey objective)
        {
            _showingObjective.Add(session.Character.CharacterId);
            return session.SendPacketAsync(new SinfoPacket { Message = _gameLanguage[objective, session.Account.Language] });
        }

        internal Task HideObjectiveAsync(ClientSession session)
        {
            _showingObjective.Remove(session.Character.CharacterId);
            return session.SendPacketAsync(new SinfoPacket { Message = string.Empty });
        }

        // The window with the run's lives and objective counters. Packet traces show the kill-everything goal
        // pending from the start and done once met.
        private MinfoPacket? GenerateMissionInfo()
        {
            if (_host.MissionLives is not { } lives)
            {
                return null;
            }

            var objectives = _script.Definition.Objectives;
            var definition = _script.Definition;
            return new MinfoPacket
            {
                KillAllMonsters = !definition.KillsAllMonsters ? MinfoObjectiveState.None
                    : _killedAll ? MinfoObjectiveState.Completed : MinfoObjectiveState.Pending,
                GoToExit = _hasExit,
                KillMonster = Counter(objectives.FirstOrDefault(o => o.Kind == ObjectiveKind.KillMonster)),
                CollectItem = Counter(objectives.FirstOrDefault(o => o.Kind == ObjectiveKind.CollectItem)),
                Conversation = Talks(objectives.FirstOrDefault(o => o.Kind == ObjectiveKind.Conversation)),
                InteractObjects = Counter(objectives.FirstOrDefault(o => o.Kind == ObjectiveKind.UseObject)),
                ProtectNpc = definition.ProtectsNpc,
                MaxLives = lives
            };

            MinfoObjectiveSubPacket Counter(InstanceObjective? objective) => objective == null
                ? MinfoObjectiveSubPacket.None
                : new MinfoObjectiveSubPacket
                {
                    Vnum = objective.VNum,
                    Current = Done(objective),
                    Total = objective.Count
                };

            // The talk counter carries no vnum.
            MinfoConversationSubPacket Talks(InstanceObjective? objective) => objective == null
                ? MinfoConversationSubPacket.None
                : new MinfoConversationSubPacket { Had = Done(objective), Total = objective.Count };

            int Done(InstanceObjective objective) =>
                Math.Min(objective.Count, _objectiveProgress.GetValueOrDefault((objective.Kind, objective.VNum)));
        }

        private Task BroadcastMissionInfoAsync() =>
            !IsOver && GenerateMissionInfo() is { } missionInfo ? BroadcastAsync(missionInfo) : Task.CompletedTask;
    }
}

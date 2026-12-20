//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Instances.Abstractions;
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
    // Dialogs, messages, objectives and the mission window.
    public partial class ScriptedInstanceRun
    {
        public void Say(int room, short vNum, Game18NConstString line)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () => mapInstance.SendPacketsAsync(mapInstance.EnumerateMonsters()
                .Where(m => m.VNum == vNum && m.IsAlive)
                .Select(m => (IPacket)m.GenerateSayi(SayColorType.Default, line))
                .ToList())));
        }

        public Task DialogClosedAsync(long characterId) => RunAsync(() => CloseDialogAsync(characterId));

        private async Task CloseDialogAsync(long characterId)
        {
            if (EndState != null || _abandoned || !_openDialogs.Remove(characterId, out var closed)
                || !_closedDialogs.Add(closed))
            {
                return;
            }

            Advance(ObjectiveKind.Conversation, (short)closed.Dialog);

            if (_roomDialogs.TryGetValue(closed.Room, out var shown) && shown == closed.Dialog)
            {
                _roomDialogs.Remove(closed.Room);
            }

            var closedRoom = _rooms[closed.Room];
            _pending.Add(() => OnRoom(closedRoom, () =>
            {
                foreach (var monster in closedRoom.EnumerateMonsters())
                {
                    if (monster.Dialog == closed.Dialog)
                    {
                        monster.Dialog = null;
                    }
                }

                return Task.CompletedTask;
            }));

            if (_openDialogs.Count == 0)
            {
                ResumeClock();
            }

            await CallScriptAsync(run => _script.OnDialogClosed(run, closed.Room, closed.Dialog));
            if (EndState == null && !_abandoned && !_roomDialogs.ContainsKey(closed.Room)
                && _heldClears.Remove(closed.Room)
                && (_lockers.ContainsKey(closed.Room) || _aliveByRoom.GetValueOrDefault(closed.Room) == 0))
            {
                await RoomClearedAsync(closed.Room);
            }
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
                if (EndState != null || _abandoned || RoomOf(mapInstanceId) is not { } room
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

        public void Dialog(int room, int dialog)
        {
            var mapInstance = _rooms[room];
            if (!_closedDialogs.Contains((room, dialog)))
            {
                _roomDialogs[room] = dialog;
            }

            if (PlayersOf(mapInstance).Any())
            {
                PauseClock();
            }

            _pending.Add(async () =>
            {
                foreach (var player in PlayersOf(mapInstance).ToList())
                {
                    await ShowDialogAsync(player, room, dialog);
                }
            });
        }

        private Task ShowDialogAsync(PlayerComponentBundle player, int room, int dialog)
        {
            _openDialogs[player.CharacterId] = (room, dialog);
            return player.SendPacketAsync(new NpcReqPacket
            {
                Type = VisualType.Player,
                TargetId = player.CharacterId,
                Data = dialog
            });
        }

        public void ShowCountdown(int room, TimeSpan length)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => _host.CountdownAsync(this, mapInstance, length));
        }

        // Work a host starts from a script verb; it runs once the script's step has returned.
        public void Queue(Func<Task> work) => _pending.Add(work);

        public void Message(Game18NConstString message)
        {
            _pending.Add(() => BroadcastAsync(I18NPackets.Msgi(MessageType.Default, message)));
        }

        public void Message(Game18NConstString message, long value)
        {
            _pending.Add(() => BroadcastAsync(I18NPackets.Msgi(MessageType.Default, message, 4, value)));
        }

        public void Message(LanguageKey message, params object[] arguments)
        {
            _pending.Add(async () =>
            {
                foreach (var session in Players().ToList())
                {
                    // The client holds no text for these lines, so the i18n msgi cannot carry them.
#pragma warning disable CS0618
                    await session.SendPacketAsync(new MsgPacket
                    {
                        Type = MessageType.Default,
                        Message = _gameLanguage[message, session.Account.Language, arguments]
                    });
#pragma warning restore CS0618
                }
            });
        }

        public void Objective(int room, LanguageKey objective)
        {
            _roomObjectives[room] = objective;
            StartMission(room, session => ShowObjectiveAsync(session, objective));
        }

        public void Objective(int room)
        {
            _roomObjectives.Remove(room);
            StartMission(room, HideObjectiveAsync);
        }

        private void StartMission(int room, Func<ClientSession, Task> showObjective)
        {
            var missionStarted = new RsfmPacket
            {
                TimeSpaceId = _script.Definition.Id, Type = RsfmPacketType.RoomMissionStarted, Width = 0, Height = 0
            };
            foreach (var session in SessionsIn(room))
            {
                _pending.Add(async () =>
                {
                    await showObjective(session);
                    await session.SendPacketAsync(missionStarted);
                });
            }
        }

        private IEnumerable<ClientSession> SessionsIn(int room) =>
            _sessionRegistry.GetClientSessionsByMapInstance(_rooms[room].MapInstanceId).Where(s => s.HasPlayerEntity).ToList();

        private Task ShowObjectiveAsync(ClientSession session, LanguageKey objective)
        {
            _showingObjective.Add(session.Character.CharacterId);
            return session.SendPacketAsync(new SinfoPacket { Message = _gameLanguage[objective, session.Account.Language] });
        }

        private Task HideObjectiveAsync(ClientSession session)
        {
            _showingObjective.Remove(session.Character.CharacterId);
            return session.SendPacketAsync(new SinfoPacket { Message = string.Empty });
        }

        public void Message(int room, Game18NConstString message)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () => mapInstance.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message))));
        }

        public void Message(int room, LanguageKey message, params object[] arguments)
        {
            _pending.Add(async () =>
            {
                foreach (var session in SessionsIn(room))
                {
#pragma warning disable CS0618
                    await session.SendPacketAsync(new MsgPacket
                    {
                        Type = MessageType.Default,
                        Message = _gameLanguage[message, session.Account.Language, arguments]
                    });
#pragma warning restore CS0618
                }
            });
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
            EndState == null && GenerateMissionInfo() is { } missionInfo ? BroadcastAsync(missionInfo) : Task.CompletedTask;
    }
}

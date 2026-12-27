//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Algorithm.LevelRequirementService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    [UsedImplicitly]
    public sealed class ChangeClassHandler(
        IClassChangeService classChangeService,
        ILevelRequirementService levelRequirementService) : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.ChangeClass;

        public NrunOrigin Origin => NrunOrigin.DialogLine;

        public async Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            if (packet.Type is null or <= 0 or >= 4 || target is not NpcComponentBundle)
            {
                return;
            }

            if (session.Character.Class != (byte)CharacterClassType.Adventurer)
            {
                return;
            }

            if (!session.Character.Group.IsEmpty)
            {
                await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.CantUseInGroup));
                return;
            }

            if (!levelRequirementService.CanChangeClass(session.Character.Level, session.Character.JobLevel))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanNotChangeJobAtThisLevel));
                await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CanNotChangeJobAtThisJobLevel));
                return;
            }

            await classChangeService.ChangeClassAsync(session, (CharacterClassType)packet.Type);
        }
    }
}

//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    internal static class CommandAnswers
    {
        public static Task ShowHelpAsync(this ClientSession session, ICommandPacket command) =>
            session.SendPacketAsync(session.Character.GenerateSay(command.Help(), SayColorType.Yellow));

        public static Task CannotFindAsync(this ClientSession session, object what) =>
            session.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.CanNotFind, 1, what));

        // For a command whose effect the one who typed it does not see.
        public static Task ConfirmAsync(this ClientSession session, IGameLanguageLocalizer localizer, ICommandPacket command, string? characterName = null) =>
            session.SendPacketAsync(session.Character.GenerateSay(
                localizer[LanguageKey.COMMAND_DONE, session.Account.Language, $"{command.Header} {characterName}".Trim()], SayColorType.Green));
    }
}

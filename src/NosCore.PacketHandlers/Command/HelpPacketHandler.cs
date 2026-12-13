//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class HelpPacketHandler(IGameLanguageLocalizer gameLanguageLocalizer) : PacketHandler<HelpPacket>, IWorldPacketHandler
    {
        private static readonly Lazy<IReadOnlyList<(AuthorityType Authority, string Help)>> Commands = new(() =>
            typeof(HelpPacket).Assembly.GetTypes()
                .Where(t => typeof(ICommandPacket).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false })
                .OrderBy(t => t.Name)
                .Select(t => (t.GetCustomAttribute<CommandPacketHeaderAttribute>(), Activator.CreateInstance(t) is ICommandPacket command ? command.Help() : ""))
                .Where(c => c.Item1 != null)
                .Select(c => (c.Item1?.Authority ?? AuthorityType.User, c.Item2))
                .ToList());

        public override async Task ExecuteAsync(HelpPacket helpPacket, ClientSession session)
        {
            await session.SendPacketAsync(session.Character.GenerateSay(
                gameLanguageLocalizer[LanguageKey.HELP_COMMAND_HEADER, session.Account.Language], SayColorType.Red));
            foreach (var (authority, help) in Commands.Value)
            {
                if (authority <= session.Account.Authority && !string.IsNullOrEmpty(help))
                {
                    await session.SendPacketAsync(session.Character.GenerateSay(help, SayColorType.Green));
                }
            }
        }
    }
}

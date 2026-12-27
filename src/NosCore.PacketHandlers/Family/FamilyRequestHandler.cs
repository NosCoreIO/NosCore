//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using System.Threading.Tasks;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;

namespace NosCore.PacketHandlers.Family
{
    // What only a family's members ask for. The client lets anyone type it, so whoever may not ask is told why.
    public abstract class FamilyRequestHandler<TPacket> : PacketHandler<TPacket> where TPacket : IPacket
    {
        protected virtual bool IsForTheHeadOnly => false;

        public sealed override Task ExecuteAsync(TPacket packet, ClientSession session)
        {
            if (session.Character.Family is not { } family)
            {
                return session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.OnlyFamilyMemberCanUse));
            }

            return IsForTheHeadOnly && family.AuthorityOf(session.Character.CharacterId) != FamilyAuthority.Head
                ? session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotAuthorized))
                : ExecuteInFamilyAsync(packet, session);
        }

        protected abstract Task ExecuteInFamilyAsync(TPacket packet, ClientSession session);
    }
}

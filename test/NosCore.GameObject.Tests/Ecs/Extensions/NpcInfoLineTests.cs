//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Extensions
{
    [TestClass]
    public class NpcInfoLineTests
    {
        private static NpcMonsterDto Cuby() => new() { NpcMonsterVNum = 303, Level = 35, MaxHp = 1360, MaxMp = 630 };

        [TestMethod]
        public void TheClientNamesTheMonsterItself()
        {
            PacketAssert.AreEqual(new EInfoNpcMonsterPacket
            {
                SubType = 10,
                NpcMonsterVNum = 303,
                Level = 35,
                MaxHp = 1360,
                MaxMp = 630,
                Morph = -1,
                Name = "@",
                SpecialistName = Game18NConstString.Undefined,
                Unknown = 0,
            }, Cuby().GenerateNpcInfo());
        }
    }
}

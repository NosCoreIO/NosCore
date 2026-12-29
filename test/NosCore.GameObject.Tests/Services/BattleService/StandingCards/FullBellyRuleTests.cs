//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.StandingCards;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService.StandingCards;

[TestClass]
public class FullBellyRuleTests
{
    [TestMethod]
    public async Task OnlyTheCurrentTierShowsAsFullnessRisesAndFalls()
    {
        var world = await TestWorld.CreateAsync();
        var session = await world.CreateSessionAsync();
        var cards = world.Freeze<Mock<ICardCatalog>>();
        foreach (var (id, trigger) in new (short, CardTrigger)[]
                 { (861, CardTrigger.FullBellyI), (862, CardTrigger.FullBellyII), (863, CardTrigger.FullBellyIII) })
        {
            var card = new CardDto { CardId = id, GroupId = 861, Trigger = trigger };
            cards.Setup(c => c.GetTriggeredCard(trigger)).Returns(card);
            cards.Setup(c => c.GetCard(id)).Returns(card);
            cards.Setup(c => c.GetCardBCards(id)).Returns([]);
        }

        world.UseReal<IBuffService, BuffService>();
        var buffs = world.Create<IBuffService>();
        var service = world.Create<StandingCardService>();
        foreach (var (total, expected) in new (int, short)[]
                 { (25_000, 861), (25_001, 862), (75_001, 863), (75_000, 862), (1, 861) })
        {
            session.LastPackets.Clear();
            session.Character.Fullness = total;
            await service.RefreshAsync(session.Character);
            await service.RefreshAsync(session.Character);

            Assert.AreEqual(expected, buffs.GetActiveBuffs(session.Character).Single().CardId);
            var icon = session.LastPackets.OfType<BfPacket>().Single(p => p.Buff?.BuffId == expected);
            Assert.IsNotNull(icon.Buff);
            Assert.AreEqual(0, icon.Buff.Duration);
            Assert.AreEqual(session.Character.Level, icon.BuffLevel);
            Assert.IsTrue(session.LastPackets.OfType<VbPacket>().Any(p => p.CardId == expected && p.IsActivated));
        }

        session.Character.Fullness = 0;
        await service.RefreshAsync(session.Character);
        Assert.AreEqual(0, buffs.GetActiveBuffs(session.Character).Count);
    }
}

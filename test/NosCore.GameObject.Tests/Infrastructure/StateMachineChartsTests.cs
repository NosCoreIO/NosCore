//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.TalentArenaService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using Stateless;
using Stateless.Graph;
using Stateless.Reflection;
using VerifyMSTest;

namespace NosCore.GameObject.Tests.Infrastructure
{
    [TestClass]
    public class StateMachineChartsTests : VerifyBase
    {
        private const string Introduction = """
            # State machines

            Generated from the code by `StateMachineChartsTests`. Each arrow is a move the code allows; any other
            move is refused and changes nothing.
            """;

        [TestMethod]
        public async Task TheDocumentationShowsEveryStateMachine()
        {
            var charts = await ChartsAsync();
            var charted = charts.Select(c => c.Owner).Distinct().ToList();
            CollectionAssert.AreEquivalent(OwnersOfAMachine().ToList(), charted, "every state machine has a chart");

            var document = new StringBuilder(Introduction);
            foreach (var chart in charts)
            {
                document.Append($"\n\n## {chart.Title}\n\n{chart.About} (`{chart.Owner.Name}`)\n\n```mermaid\n{MermaidGraph.Format(chart.Moves).Trim()}\n```");
            }

            await Verify(document.Append('\n').ToString(), "md").UseDirectory("../../../documentation").UseFileName("state-machines");
        }

        private static async Task<List<Chart>> ChartsAsync()
        {
            var world = await TestWorld.CreateAsync();
            var player = (await world.CreateSessionAsync()).Character;
            var fighter = new TalentArenaFighter(new TalentArenaSeat(1, Guid.Empty, 0, 0), ArenaTeamType.Zenas);

            return
            [
                new("Connection", typeof(SessionLife), "From connecting to a channel until the client leaves it.", new SessionLife().Moves),
                new("Player's life", typeof(PlayerLife), "From the killing blow until the player stands again.", PlayerLife.Of(player).GetInfo()),
                new("What keeps a player busy", typeof(PlayerOccupation), "Trading and keeping a private shop, one at a time. A blow ends either. Until then the player cannot fight, use items or change gear.", PlayerOccupation.Of(player).GetInfo()),
                new("Player's form", typeof(PlayerForm), "What a player appears and moves as. On a mount only HP and MP potions, snacks and the mount's own items work.", PlayerForm.Of(player).GetInfo()),
                new("Pet or partner", typeof(MateLife), "Where a mate stands with its owner.", MateLife.Of(new Mate { NpcMonster = new NpcMonsterDto(), GearEffects = _ => [] }).GetInfo()),
                new("Raid, or time-space without a question", typeof(RunLife), "A run that starts as soon as somebody walks in.", new RunLife(false).Moves),
                new("Time-space that asks first", typeof(RunLife), "A run whose opener confirms the start.", new RunLife(true).Moves),
                new("Talent Arena fighter", typeof(TalentArenaFighter), "One of a match's six fighters.", fighter.Moves),
            ];
        }

        private static IEnumerable<Type> OwnersOfAMachine() => typeof(PlayerLife).Assembly.GetTypes()
            .Where(type => type != typeof(StateMachineExtensions) && type
                .GetMembers(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Any(member => IsAMachine(member switch
                {
                    FieldInfo field => field.FieldType,
                    MethodInfo method => method.ReturnType,
                    _ => null,
                })));

        private static bool IsAMachine(Type? type) => type is { IsGenericType: true } && type.GetGenericTypeDefinition() == typeof(StateMachine<,>);

        private sealed record Chart(string Title, Type Owner, string About, StateMachineInfo Moves);
    }
}

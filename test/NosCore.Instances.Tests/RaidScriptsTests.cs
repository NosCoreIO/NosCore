//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Instances.Scripting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Instances.Tests
{
    [TestClass]
    public class RaidScriptsTests
    {
        private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "instances");

        public static IEnumerable<object[]> Raids() =>
            Directory.GetFiles(Folder, "raid-*.csx").Select(path => new object[] { Path.GetFileNameWithoutExtension(path) });

        [TestMethod]
        [DynamicData(nameof(Raids))]
        public async Task TheBossOfARaidShowsItsHpBar(string name)
        {
            var script = await new CsxInstanceScriptLoader(Folder).LoadAsync(name)
                ?? throw new AssertFailedException($"{name}.csx did not load.");
            var run = new RecordingRun();

            script.OnFirstEnter(run);
            for (var room = 1; room <= script.Definition.Rooms.Count; room++)
            {
                script.OnRoomEntered(run, room);
            }

            var bosses = run.Summoned.Where(m => m.VNum == script.Definition.BossVNum).ToList();
            Assert.IsNotEmpty(bosses);
            Assert.IsTrue(bosses.All(m => m.IsBoss));
        }
    }
}

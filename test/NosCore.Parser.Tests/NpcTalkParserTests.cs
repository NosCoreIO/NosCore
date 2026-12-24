//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class NpcTalkParserTests
    {
        private readonly TempFolder _folder = new();
        private readonly List<NpcTalkButtonDto> _buttons = [];
        private readonly List<NpcTalkDto> _talks = [];
        private readonly NpcTalkParser _parser;

        public NpcTalkParserTests()
        {
            var talks = DaoMock.Create<NpcTalkDto, short>();
            talks.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<NpcTalkDto>>()))
                .Callback<IEnumerable<NpcTalkDto>>(_talks.AddRange)
                .ReturnsAsync(true);
            var buttons = DaoMock.Create<NpcTalkButtonDto, Guid>();
            buttons.Setup(s => s.LoadAllAsync()).ReturnsAsync(() => _buttons.ToList());
            buttons.Setup(s => s.TryDeleteAsync(It.IsAny<IEnumerable<Guid>>()))
                .Returns((IEnumerable<Guid> ids) =>
                {
                    var deleted = _buttons.Where(b => ids.Contains(b.NpcTalkButtonId)).ToList();
                    _buttons.RemoveAll(deleted.Contains);
                    return Task.FromResult<IEnumerable<NpcTalkButtonDto>?>(deleted);
                });
            buttons.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<NpcTalkButtonDto>>()))
                .Callback<IEnumerable<NpcTalkButtonDto>>(rows =>
                {
                    foreach (var row in rows)
                    {
                        _buttons.RemoveAll(b => b.NpcTalkButtonId == row.NpcTalkButtonId);
                        _buttons.Add(row);
                    }
                })
                .ReturnsAsync(true);
            _parser = new NpcTalkParser(talks.Object, buttons.Object, NullLoggerFactory.Instance,
                TestLocalizers.Log);
        }

        [TestInitialize]
        public void Setup()
        {
            File.WriteAllText(Path.Combine(_folder, "npctalk.dat"), string.Join("\r",
                "# npc talk",
                "% 1",
                "t zts1e",
                "s 0",
                "b zts3677e  . shopping 3 0",
                "b zts3678e  . n_talk 54 0&@",
                "b zts7087e  . n_run 14 0",
                "% 54",
                "t zts54e",
                "b zts5966e  . n_run 3002 0",
                "b zts5967e  . n_run 3002 1",
                "b zts5967e  . n_run 3002 1",
                "b zts5968e  . n_run 9999 0",
                "s 1",
                "c zts5969e",
                "% c",
                "c zts5970e",
                "b zts5971e  . n_run 3006 4530",
                "% 542",
                "t zts24035e",
                "% 9700",
                "t zts9700e",
                "b zts18090e  . n_run 201 0&@KR T_KR"));
        }

        [TestCleanup]
        public void Cleanup() => _folder.Dispose();

        private string Buttons() => string.Join(" ", _buttons
            .OrderBy(b => b.DialogId).ThenBy(b => b.Runner).ThenBy(b => b.Argument)
            .Select(b => $"{b.DialogId}:{(short?)b.Runner}:{b.Argument}"));

        [TestMethod]
        public async Task EachDialogKeepsItsRunButtonsOnce()
        {
            await _parser.ParseAsync(_folder);

            Assert.AreEqual("1:14:0 54:3002:0 54:3002:1 54:3006:4530 9700:201:0", Buttons());
        }

        [TestMethod]
        public async Task ADialogWhoseShopSignIsNotItsTitleTakesTheListedText()
        {
            await _parser.ParseAsync(_folder);

            Assert.AreEqual("zts1e", _talks.Single(t => t.DialogId == 1).NameI18NKey);
            Assert.AreEqual("zts20892e", _talks.Single(t => t.DialogId == 542).NameI18NKey);
        }

        [TestMethod]
        public async Task APageMarkerInsideADialogKeepsTheButtonsAfterIt()
        {
            await _parser.ParseAsync(_folder);

            Assert.IsTrue(_buttons.Any(b => b is { DialogId: 54, Runner: NrunRunnerType.GetXQuest, Argument: 4530 }));
        }

        [TestMethod]
        public async Task ParsingAgainKeepsEveryButtonsId()
        {
            await _parser.ParseAsync(_folder);
            var ids = _buttons.Select(b => b.NpcTalkButtonId).ToHashSet();

            await _parser.ParseAsync(_folder);

            Assert.IsTrue(ids.SetEquals(_buttons.Select(b => b.NpcTalkButtonId)));
        }

        [TestMethod]
        public async Task AButtonOpeningAnotherPageStoredEarlierIsRemoved()
        {
            _buttons.Add(new NpcTalkButtonDto { NpcTalkButtonId = Guid.NewGuid(), DialogId = 1, NextDialogId = 54 });

            await _parser.ParseAsync(_folder);

            Assert.IsFalse(_buttons.Any(b => b.NextDialogId != null));
        }

        [TestMethod]
        public async Task AButtonNoLongerInTheFileIsRemoved()
        {
            _buttons.Add(new NpcTalkButtonDto { NpcTalkButtonId = Guid.NewGuid(), DialogId = 54, Runner = NrunRunnerType.GetQuestHigherTimeSpaceScore, Argument = 7 });

            await _parser.ParseAsync(_folder);

            Assert.IsFalse(_buttons.Any(b => b.Argument == 7));
        }
    }
}

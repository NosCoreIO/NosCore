//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.SaveService
{
    // What a character owns is stored by its save alone. Written anywhere else, it is stored apart from the gold or
    // the item that paid for it, and a server that stops in between loses one or doubles the other.
    [TestClass]
    public class OwnedDataWritesTests
    {
        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly;

        private static readonly Dictionary<Type, Type[]> Writers = new()
        {
            [typeof(CharacterFishDto)] = [typeof(CaughtFishPart)],
            [typeof(CharacterQuestDto)] = [typeof(QuestPart)],
            [typeof(CharacterQuestObjectiveDto)] = [typeof(QuestPart)],
            [typeof(CharacterSkillDto)] = [typeof(CharacterCreationService), typeof(GameObject.Services.SkillService.SkillService)],
            [typeof(CompletedTimeSpaceDto)] = [typeof(CharacterCreationService), typeof(CompletedTimeSpacePart)],
            [typeof(InventoryItemInstanceDto)] = [typeof(CharacterCreationService), typeof(InventoryPart)],
            [typeof(MateDto)] = [typeof(GameObject.Services.MateService.MateService)],
            [typeof(QuicklistEntryDto)] = [typeof(CharacterCreationService), typeof(QuicklistPart)],
            [typeof(RaidHelpDto)] = [typeof(RaidRecordPart)],
            [typeof(RaidWinDto)] = [typeof(RaidRecordPart)],
            [typeof(RespawnDto)] = [typeof(RespawnPart)],
            [typeof(StaticBonusDto)] = [typeof(StaticBonusPart)],
            [typeof(StaticBuffDto)] = [typeof(StaticBuffService)],
            [typeof(TitleDto)] = [typeof(TitlePart)],
        };

        [TestMethod]
        public void WhatACharacterOwnsIsOnlyWrittenByItsSave()
        {
            var writes = typeof(GameObject.Services.MateService.MateService).Assembly.GetTypes()
                .SelectMany(type => type.GetMethods(Declared).SelectMany(MethodCalls.In)
                    .Where(called => called.Name.StartsWith("Try", StringComparison.Ordinal)
                        && called.DeclaringType is { IsGenericType: true } dao && dao.GetGenericTypeDefinition() == typeof(IDao<,>))
                    .Select(called => (Table: called.DeclaringType.NotNull().GetGenericArguments()[0], Writer: Outermost(type))))
                .Distinct().ToLookup(w => w.Table, w => w.Writer);

            foreach (var (table, writers) in Writers)
            {
                CollectionAssert.AreEquivalent(writers, writes[table].ToList(),
                    $"{table.Name} is written by {string.Join(", ", writes[table].Select(w => w.Name))}. "
                    + "Change it in memory and let the character's save store it.");
            }
        }

        // An async method's body lives in a type nested in the one that wrote it.
        private static Type Outermost(Type type) => type.DeclaringType is { } outer ? Outermost(outer) : type;
    }
}

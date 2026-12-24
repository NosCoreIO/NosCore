//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers.Generic;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public class CardParser(IDao<CardDto, short> cardDao, IDao<BCardDto, int> bcardDao, ILoggerFactory loggerFactory, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertCardsAsync(input.Folder);

        //  VNUM	CardId
        //  NAME    Name
        //
        //  GROUP	Level	0
        //  STYLE	Kind	BuffType	0	HasLastingEffect	PartnerSkillRank
        //  EFFECT	0	0
        //  TIME	Duration	Delay
        //  1ST	Type	SubType	Chance	ThirdData	FirstData	SecondData	(x3)
        //  2ST	Type	SubType	Chance	ThirdData	FirstData	SecondData	(x2)
        //  LAST	0	0
        //  DESC Description
        //
        //  END
        //#========================================================
        private readonly string _fileCardDat = $"{Path.DirectorySeparatorChar}Card.dat";

        public FluentParserBuilder<CardDto> BuildParser(string folder)
        {
            return FluentParserBuilder<CardDto>.Create(folder + _fileCardDat, "END", 1)
                .Field(x => x.CardId, "VNUM", 0, 2, "Card vnum")
                .Field(x => x.NameI18NKey, "NAME", 0, 2, "Localization key (zts##e)")
                .Field(x => x.Level, "GROUP", 0, 3, "Card level tier")
                .Field(x => x.EffectId, "EFFECT", 0, 2, "Visual effect id")
                .Field(x => x.BuffType, "STYLE", 0, 3, s => (BuffType)Convert.ToByte(s), "Good, neutral or bad")
                .Field(x => x.HasLastingEffect, "STYLE", 0, 5, "The EFFECT stays on the bearer until the card ends")
                .Field(x => x.Kind, "STYLE", 0, 2, s => (CardKind)Convert.ToByte(s), "0 general, 1 magic (freeze, sleep, haste), 2 poison, 3 bleeding, burns and diseases")
                .Doc("STYLE", 4, "unused", "4 on card 90 only; the client never reads it.")
                .Doc("STYLE", 6, "partnerSkillRank", "1-6 (E to S) on the early partner skill card families, 0 elsewhere; the client never reads it. A partner skill names the F card of a family and its rank picks the card: card + rank - 1 for cards 2000-3999.")
                .Field(x => x.GroupId, "GROUP", 0, 2, "Buff family: a new buff replaces an active one of the same family, except in family 0")
                .Field(x => x.Duration, "TIME", 0, 2, "Duration in deciseconds")
                .Field(x => x.Delay, "TIME", 0, 3, "Activation delay")
                .Field(x => x.TimeoutBuff, "LAST", 0, 2, "Follow-up buff id when card expires")
                .Field(x => x.TimeoutBuffChance, "LAST", 0, 3, "% chance the follow-up buff fires")
                .Field(x => x.MateExperienceBonus, chunk => MateExperienceBonuses.All.TryGetValue(Convert.ToInt16(chunk["VNUM"][0][2]), out var bonus) ? bonus : (short)0,
                    source: "MateExperienceBonuses", description: "Extra experience, in percent, the bearer's team NosMates earn")
                .Field(x => x.SpecialistExperienceBonus, chunk => SpecialistExperienceBonuses.All.GetValueOrDefault(Convert.ToInt16(chunk["VNUM"][0][2])),
                    source: "SpecialistExperienceBonuses", description: "Extra experience, in percent, the bearer's worn specialist earns")
                .Field(x => x.BCards, chunk => AddBCards(chunk),
                    source: "1ST + 2ST (5 groups of 6)", description: "Up to 5 BCards, first 3 from 1ST then 2 from 2ST");
        }

        private readonly ILogger<CardParser> _logger = loggerFactory.CreateLogger<CardParser>();

        public async Task InsertCardsAsync(string folder)
        {
            var parser = BuildParser(folder).Build(loggerFactory, logLanguage);
            var cards = (await parser.GetDtosAsync()).GroupBy(p => p.CardId).Select(g => g.First()).ToList();
            foreach (var card in cards)
            {
                HardcodeCard(card);
            }

            await cardDao.TryInsertOrUpdateAsync(cards).OrThrowAsync();
            var cardIds = cards.Select(s => (short?)s.CardId).ToHashSet();
            await bcardDao.TryDeleteAsync(await bcardDao.Where(s => cardIds.Contains(s.CardId)).Select(s => s.BCardId).ToListAsync()).OrThrowAsync();
            await bcardDao.TryInsertOrUpdateAsync(cards.Where(s => s.BCards != null).SelectMany(s => s.BCards)).OrThrowAsync();

            _logger.LogInformation(logLanguage[LogLanguageKey.CARDS_PARSED], cards.Count);
        }

        private static void HardcodeCard(CardDto card)
        {
            card.Duration = CardDurations.ByCardId.GetValueOrDefault(card.CardId, card.Duration);
            card.Trigger = CardTriggers.ByCardId.GetValueOrDefault(card.CardId, card.Trigger);
            card.LastChampionLevel = CardTriggers.LastChampionLevel.TryGetValue(card.CardId, out var lastLevel) ? lastLevel : null;
            card.SummonedHeroVNum = SummonedHeroes.ByCardId.TryGetValue(card.CardId, out var hero) ? hero : null;
            card.DebuffFamily = CardDebuffFamilies.ByGroupId.GetValueOrDefault(card.GroupId, DebuffFamily.None);
            card.WeaponShellOption = WeaponShellCards.ByCardId.TryGetValue(card.CardId, out var option) ? option : null;
            if (RunePowerCards.ByCardId.TryGetValue(card.CardId, out var rune))
            {
                card.RunePower = rune.Power;
                card.RunePowerLevel = rune.Level;
            }

            var listed = (card.BCards ?? []).Select(b => b.Effect()).ToHashSet();
            card.BCards = [.. card.BCards ?? [], .. CardEffects.ByCardId.GetValueOrDefault(card.CardId, [])
                .Where(effect => !listed.Contains(effect.Effect))
                .Select(effect => new BCardDto
                {
                    CardId = card.CardId,
                    Type = effect.Effect.Type(),
                    SubType = effect.Effect.SubType(),
                    FirstData = effect.FirstData,
                    SecondData = effect.SecondData,
                    ThirdData = effect.ThirdData,
                })];
        }

        public List<BCardDto> AddBCards(Dictionary<string, string[][]> chunks)
        {
            var list = new List<BCardDto>();
            for (var j = 0; j < 5; j++)
            {
                var key = (j > 2) ? "2ST" : "1ST";
                var i = (j > 2) ? j - 3 : j;
                var row = chunks[key][0];
                var lastCol = i * 6 + 7;
                if (row.Length <= lastCol)
                {
                    continue;
                }

                if ((row[2 + i * 6] == "-1") || (row[2 + i * 6] == "0"))
                {
                    continue;
                }

                var first = int.Parse(row[i * 6 + 6]);
                var value = EffectValue.Decode(first);
                list.Add(new BCardDto
                {
                    CardId = Convert.ToInt16(chunks["VNUM"][0][2]),
                    Type = (BCardType.CardType)byte.Parse(row[2 + i * 6]),
                    SubType = (byte)((Convert.ToByte(row[3 + i * 6]) + 1) * 10 + 1 + (first < 0 ? 1 : 0)),
                    FirstData = value.Value,
                    SecondData = int.Parse(row[7 + i * 6]) / 4,
                    ThirdData = int.Parse(row[5 + i * 6]),
                    Chance = Convert.ToByte(row[4 + i * 6]),
                    IsSideEffect = j > 2,
                    IsLevelScaled = value.IsLevelScaled,
                    IsLevelDivided = value.IsLevelDivided,
                    IsSecondLevelScaled = EffectValue.IsSecondLevelScaled(int.Parse(row[7 + i * 6]))
                });
            }

            return list;
        }
    }
}

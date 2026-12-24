//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Packets.Enumerations;

namespace NosCore.Parser.Parsers
{
    // The quests an NPC dialog button hands out without naming one: the button offers one of its
    // quests at random. Matched by the quest's title, objective NPC and reward against the dialog,
    // since neither quest.dat nor npctalk.dat links them.
    public static class DialogQuestOffers
    {
        private static readonly Dictionary<NrunRunnerType, short[]> Offers = new()
        {
            [NrunRunnerType.GetDailyQuestSerizardIceFlowerOil] = [5514],
            [NrunRunnerType.GetDailyQuestFireAlchemistHeatResistancePotion] = [5517, 5914],
            [NrunRunnerType.GetDailyQuestAkamurMerchantMilitaryEngineerEliminateMonsters] = [5515, 5905, 5906, 5908],
            [NrunRunnerType.GetDailyQuestContructionMaterial] =
                [5519, 5910, 5911, 5912, 5916, 5917, 5918, 5919, 5920, 5921],
            [NrunRunnerType.GetDailyQuestEasterMalcolmMix] = [5938, 5945],
            [NrunRunnerType.GetQuestFromNPC] = [2251, 2252, 2253, 2254, 2255],
            [NrunRunnerType.OldGetQuestEasterCalvinCoach] = [2250],
            [NrunRunnerType.GetQuestChristmasTheVikingFamily] = [5970],
            [NrunRunnerType.GetQuestGingsengDagger] = [6036],
            [NrunRunnerType.GetQuestGrahamCrusarder] = [6040],
            [NrunRunnerType.GetQuestChristmasDestroyFiends] = [6325],
            [NrunRunnerType.GetQuestAmoraStory] = [6326],
            [NrunRunnerType.GetDailyQuestEasterEvaEnergy2] = [7550],
            [NrunRunnerType.GetDailyQuestChristmasEvaEnergyHugeSnowman] = [5936],
            [NrunRunnerType.GetQuestFreshLiverPlease] = [6002],
            [NrunRunnerType.GetQuestFoxysVerdict] = [6003],
            [NrunRunnerType.GetQuestFoxHunt] = [6004],
            [NrunRunnerType.GetQuestDefeatLordMelonoth] = [7163],
            [NrunRunnerType.GetDailyQuestReturnOfTheMelonLord] = [7724],
            [NrunRunnerType.GetDailyQuestLabOnAlert] = [7725],
            [NrunRunnerType.GetQuestThePathToTheLostCatacombs] = [7547],
            [NrunRunnerType.GetQuestEasterNotEnoughIngredients] = [7551],
            [NrunRunnerType.GetQuestCauseForTheArrival] = [6500],
            // The only Valentine's quest line, and the one that reports back to Amora.
            [NrunRunnerType.GetQuestAmoraValentinesDay] = [6360],
            [NrunRunnerType.GetQuestTheCursed13] = [6369],
            // The only quest about Bigfoot, which the Snow Fairy asks to look for.
            [NrunRunnerType.GetQuestTheSearchForBigfoot] = [6370],
            // Teoman Topp's Trick or Treat button; the dialog's speaker is the NPC the quest brings the pumpkin to.
            [NrunRunnerType.GetDailyQuestHalloweenTeomanTopp] = [5930],
            // Crusader Graham's "Missing Scout": Missing Patrol is the only quest of his that no other quest leads to.
            [NrunRunnerType.GetQuestMissingScout] = [6077],
            // The two choices in The Survivor's closing talk: pour the spring water on his wounds, or hurry him to town.
            [NrunRunnerType.QuestMissingScoutOption1] = [6087],
            [NrunRunnerType.QuestMissingScoutOption2] = [6111],
            // The first quest of Barni's Soul, and the only one that follows no other.
            [NrunRunnerType.GetQuestBarnisSoul] = [6134],
            // The two choices at the end of Gambling Debts (2): pay Ragnar's debts, or settle them through Teodor Topp.
            [NrunRunnerType.QuestGamblingDebtsPayGold] = [6146],
            [NrunRunnerType.QuestGamblingDebtsAskTeodorTopp] = [6152],
            // Ragnar's and Frigg's quests that no other quest leads to.
            [NrunRunnerType.GetQuestFromRagnar] = [6166],
            [NrunRunnerType.GetQuestFromFrigg] = [6208],
            // The Water Heroine's "New Information", which follows The Forgotten Masters.
            [NrunRunnerType.GetSecondMartialArtistQuest] = [6307],
            // Litatiz's "The Convention (Main Quest Act 7.2)", titled like the first quest of that line.
            [NrunRunnerType.GetAct72Quest] = [6741],
            // The demon-possession line, the only Martial Artist quest line no other quest leads to.
            [NrunRunnerType.GetQuestFilledWithEvilEnergy] = [6345],
            // Jennifer's only quest, which no other quest leads to.
            [NrunRunnerType.GetQuestJeniffer] = [6242],
            // Slugg asks for a slice of Easter cake for the story; the quest's closing talk is that story (466).
            [NrunRunnerType.TriggerDialogHistoryMarchHare] = [6331],
            // The first quest of each of these lines, the only one no other quest leads to.
            [NrunRunnerType.GetQuestHeroesOfFire] = [5954],
            [NrunRunnerType.GetQuestGlacerusTheIceCold] = [5982],
            [NrunRunnerType.GetQuestSomeoneWhoKnowsTheTruth] = [6005],
            [NrunRunnerType.GetQuestBewitchedSoldiers] = [6021],
            // Santa Claus's monster hunts, one per level range; each leads to the report quest 2226.
            [NrunRunnerType.OldGetQuestChristmasEliminateMonsters] =
                [2210, 2211, 2212, 2213, 2214, 2215, 2216, 2217, 2218, 2219, 2220, 2221, 2222, 2223, 2224, 2225,
                 2227, 2228, 2229, 2230, 2231, 2232, 2233, 2234, 2235],
        };

        // Buttons whose argument picks the quest: the quest at that index. The score quest buttons
        // are labelled with the level range of the quest they stand for.
        private static readonly Dictionary<NrunRunnerType, short[]> Choices = new()
        {
            [NrunRunnerType.GetQuestHigherTimeSpaceScore] =
                [900, 901, 902, 903, 904, 905, 906, 907, 908, 909, 910, 911, 912, 913],
        };

        public static NrunRunnerType? OfferedBy(short questId) =>
            Offers.Concat(Choices).Where(o => o.Value.Contains(questId)).Select(o => (NrunRunnerType?)o.Key).FirstOrDefault();

        public static short? OfferOption(short questId) =>
            Choices.Values.Where(c => c.Contains(questId)).Select(c => (short?)Array.IndexOf(c, questId)).FirstOrDefault();
    }
}

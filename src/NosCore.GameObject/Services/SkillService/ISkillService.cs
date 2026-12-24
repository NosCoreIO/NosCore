using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.SkillService
{
    public interface ISkillService
    {
        Task LoadSkill(PlayerComponentBundle character);

        /// <summary>Stores the skills held and drops the rows of the forgotten ones; part of the character's save.</summary>
        Task<bool> SaveAsync(PlayerComponentBundle character);

        Task LoadSpecialistSkillsAsync(PlayerComponentBundle character, short morph, byte spLevel);

        /// <summary>
        /// Adds the skills of the worn specialist that its level now allows, keeping the cooldowns of
        /// those already known, and announces them; false when there was none to add.
        /// </summary>
        Task<bool> LearnSpecialistSkillsAsync(PlayerComponentBundle character, short morph, byte spLevel);

        /// <summary>Removes the specialist skills and sends the class list back.</summary>
        Task UnloadSpecialistSkillsAsync(PlayerComponentBundle character);

        /// <summary>
        /// Teaches an adventurer every skill the job level allows; the other classes buy theirs. With <paramref name="announce"/>, as on a
        /// job level-up, a newly learnt skill is told in the chat and across the screen and the
        /// quick bar is redrawn.
        /// </summary>
        Task<bool> LearnAdventurerSkillsAsync(PlayerComponentBundle character, bool announce = false);

        /// <summary>
        /// Teaches a skill bought from a skill shop, charging its price. An upgrade of the same kind
        /// as one already known waits for the player to agree to replace it, unless
        /// <paramref name="replace"/> says they already did.
        /// </summary>
        Task<SkillPurchase> BuyAsync(PlayerComponentBundle character, SkillDto skill, bool replace = false);

        /// <summary>Inks a tattoo; the caller sends the skill list.</summary>
        void LearnTattoo(PlayerComponentBundle character, SkillDto tattoo, byte level = 0);

        /// <summary>
        /// Deletes a class skill at a skill teacher, refusing the class's basic attacks, a skill a plus
        /// skill is still learned on, and any deletion while a skill is cooling down.
        /// </summary>
        Task DeleteAsync(PlayerComponentBundle character, short skillVNum);

        /// <summary>Teaches the passive a skill book holds, for free; false when it is refused.</summary>
        Task<bool> LearnFromBookAsync(PlayerComponentBundle character, short skillVNum, byte bookLevel);

        /// <summary>Gives a skill for free, without the shop's checks; false when it is already known or
        /// unknown. The caller sends the skill bar once it has given them all.</summary>
        Task<bool> GrantAsync(PlayerComponentBundle character, short skillVNum);

        Task SendSkillBarAsync(PlayerComponentBundle character);
    }
}

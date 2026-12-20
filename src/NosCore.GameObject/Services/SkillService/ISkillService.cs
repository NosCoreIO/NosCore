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

        Task LoadSpecialistSkillsAsync(PlayerComponentBundle character, short morph, byte spLevel);

        /// <summary>
        /// Adds the skills of the worn specialist that its level now allows, keeping the cooldowns of
        /// those already known, and announces them; false when there was none to add.
        /// </summary>
        Task<bool> LearnSpecialistSkillsAsync(PlayerComponentBundle character, short morph, byte spLevel);

        /// <summary>Removes the specialist skills and sends the class list back.</summary>
        Task UnloadSpecialistSkillsAsync(PlayerComponentBundle character);

        /// <summary>
        /// Teaches every class skill the job level allows. With <paramref name="announce"/>, as on a
        /// job level-up, a newly learnt skill is told in the chat and across the screen and the
        /// quick bar is redrawn.
        /// </summary>
        Task<bool> LearnClassSkillsAsync(PlayerComponentBundle character, bool announce = false);

        /// <summary>
        /// Deletes the skills the character cannot learn right now - wrong class, or a job level
        /// they no longer have - from memory and from the database both.
        /// </summary>
        /// <remarks>
        /// A class change already emptied the in-memory list; the rows behind it stayed, and
        /// came back on the next login. See the implementation for what that did.
        /// </remarks>
        Task ForgetUnlearnableSkillsAsync(PlayerComponentBundle character);

        /// <summary>
        /// Teaches a skill bought from a skill shop, charging its price. An upgrade of the same kind
        /// as one already known waits for the player to agree to replace it, unless
        /// <paramref name="replace"/> says they already did.
        /// </summary>
        Task<SkillPurchase> BuyAsync(PlayerComponentBundle character, SkillDto skill, bool replace = false);

        /// <summary>Stores a tattoo the character was just inked with; the caller sends the skill list.</summary>
        Task LearnTattooAsync(PlayerComponentBundle character, SkillDto tattoo);

        /// <summary>Stores a worn tattoo's new level; the caller sends the skill list.</summary>
        Task SetTattooLevelAsync(CharacterSkill tattoo, byte level);

        /// <summary>Removes a worn tattoo from memory and from the database; the caller sends the skill list.</summary>
        Task RemoveTattooAsync(PlayerComponentBundle character, CharacterSkill tattoo);

        /// <summary>
        /// Deletes a class skill at a skill teacher, refusing the class's basic attacks, a skill a plus
        /// skill is still learned on, and any deletion while a skill is cooling down.
        /// </summary>
        Task DeleteAsync(PlayerComponentBundle character, short skillVNum);

        /// <summary>Teaches the passive a skill book holds, for free; false when it is refused.</summary>
        Task<bool> LearnFromBookAsync(PlayerComponentBundle character, short skillVNum);

        /// <summary>Gives a skill for free, without the shop's checks; false when it is already known or
        /// unknown. The caller sends the skill bar once it has given them all.</summary>
        Task<bool> GrantAsync(PlayerComponentBundle character, short skillVNum);

        Task SendSkillBarAsync(PlayerComponentBundle character);
    }
}

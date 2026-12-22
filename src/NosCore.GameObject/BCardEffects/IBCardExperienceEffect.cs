//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.BCardEffects;

// What a carried card line does to the experience, reputation and fairy points its holder earns.
public interface IBCardExperienceEffect
{
    static abstract void Apply(in BCardLineContext<ExperienceTotals> context);
}

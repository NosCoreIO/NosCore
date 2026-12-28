//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MateService.MateItems;

public abstract class TeacherItem(TeacherItemEffectType effect, MateType? worksOn) : IMateItem
{
    public MateType? WorksOn => worksOn;

    public virtual bool Is(Item item) =>
        item.ItemType == ItemType.Teacher && (TeacherItemEffectType)item.Effect == effect;

    public abstract Task<bool> UseAsync(PlayerComponentBundle owner, Mate mate, Item item);

    public virtual Task RefuseTargetAsync(PlayerComponentBundle owner) => Task.CompletedTask;
}

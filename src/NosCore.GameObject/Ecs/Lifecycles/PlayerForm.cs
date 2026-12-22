//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using Stateless;

namespace NosCore.GameObject.Ecs.Lifecycles;

// What a player appears and moves as. A mount hides a transformation without ending it, so getting off
// brings the specialist back; a costume scroll's monster form gives way to both.
public static class PlayerForm
{
    public static StateMachine<FormState, FormTrigger> Of(PlayerComponentBundle player)
    {
        var form = new StateMachine<FormState, FormTrigger>(() => player.Form, state => player.Form = state);

        form.Configure(FormState.Self)
            .Permit(FormTrigger.Transform, FormState.Specialist)
            .Permit(FormTrigger.Mount, FormState.Riding)
            .Permit(FormTrigger.TakeMonsterForm, FormState.Monster);

        form.Configure(FormState.Specialist)
            .Permit(FormTrigger.TransformBack, FormState.Self)
            .Permit(FormTrigger.Mount, FormState.RidingAsSpecialist);

        form.Configure(FormState.Riding)
            .Permit(FormTrigger.Dismount, FormState.Self);

        form.Configure(FormState.RidingAsSpecialist)
            .Permit(FormTrigger.Dismount, FormState.Specialist)
            .Permit(FormTrigger.TransformBack, FormState.Riding);

        form.Configure(FormState.Monster)
            .Permit(FormTrigger.LeaveMonsterForm, FormState.Self)
            .Permit(FormTrigger.Transform, FormState.Specialist)
            .Permit(FormTrigger.Mount, FormState.Riding);

        return form;
    }

    public static bool Transform(this PlayerComponentBundle player) => Of(player).TryFire(FormTrigger.Transform);

    public static bool TransformBack(this PlayerComponentBundle player) => Of(player).TryFire(FormTrigger.TransformBack);

    public static bool Mount(this PlayerComponentBundle player) => Of(player).TryFire(FormTrigger.Mount);

    public static bool Dismount(this PlayerComponentBundle player) => Of(player).TryFire(FormTrigger.Dismount);

    public static bool TakeMonsterForm(this PlayerComponentBundle player, int morph)
    {
        if (!Of(player).TryFire(FormTrigger.TakeMonsterForm))
        {
            return false;
        }

        player.MonsterMorph = morph;
        return true;
    }

    public static bool LeaveMonsterForm(this PlayerComponentBundle player) =>
        Of(player).TryFire(FormTrigger.LeaveMonsterForm);
}

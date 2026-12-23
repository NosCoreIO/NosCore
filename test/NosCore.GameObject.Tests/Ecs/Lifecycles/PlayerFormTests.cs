//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Infrastructure;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Lifecycles
{
    [TestClass]
    public class PlayerFormTests
    {
        private static readonly Dictionary<(FormState, FormTrigger), FormState> Allowed = new()
        {
            [(FormState.Self, FormTrigger.Transform)] = FormState.Specialist,
            [(FormState.Self, FormTrigger.Mount)] = FormState.Riding,
            [(FormState.Self, FormTrigger.TakeMonsterForm)] = FormState.Monster,
            [(FormState.Specialist, FormTrigger.TransformBack)] = FormState.Self,
            [(FormState.Specialist, FormTrigger.Mount)] = FormState.RidingAsSpecialist,
            [(FormState.Riding, FormTrigger.Dismount)] = FormState.Self,
            [(FormState.RidingAsSpecialist, FormTrigger.Dismount)] = FormState.Specialist,
            [(FormState.RidingAsSpecialist, FormTrigger.TransformBack)] = FormState.Riding,
            [(FormState.Monster, FormTrigger.LeaveMonsterForm)] = FormState.Self,
            [(FormState.Monster, FormTrigger.Transform)] = FormState.Specialist,
            [(FormState.Monster, FormTrigger.Mount)] = FormState.Riding,
        };

        private PlayerComponentBundle _player;

        [TestInitialize]
        public async Task SetupAsync()
        {
            var world = await TestWorld.CreateAsync();
            _player = (await world.CreateSessionAsync()).Character;
        }

        [TestMethod]
        public void OnlyTheListedMovesAreAllowedAndTheOthersChangeNothing()
        {
            foreach (var state in Enum.GetValues<FormState>())
            {
                foreach (var trigger in Enum.GetValues<FormTrigger>())
                {
                    _player.Form = state;

                    var allowed = Allowed.TryGetValue((state, trigger), out var next);

                    Assert.AreEqual(allowed, PlayerForm.Of(_player).TryFire(trigger), $"{trigger} while {state}");
                    Assert.AreEqual(allowed ? next : state, _player.Form, $"{trigger} while {state}");
                }
            }
        }

        [TestMethod]
        [DataRow(FormState.Self, false, false, false)]
        [DataRow(FormState.Specialist, true, false, false)]
        [DataRow(FormState.Riding, false, true, false)]
        [DataRow(FormState.RidingAsSpecialist, true, true, false)]
        [DataRow(FormState.Monster, false, false, true)]
        public void EachFormSaysWhatThePlayerIs(FormState form, bool transformed, bool riding, bool monster)
        {
            _player.Form = form;

            Assert.AreEqual((transformed, riding, monster), (_player.UseSp, _player.IsVehicled, _player.InMonsterForm));
        }
    }
}

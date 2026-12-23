//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace NosCore.Tests.Shared
{
    // Reads compiled code, for the tests that check who may call what.
    public static class MethodCalls
    {
        private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => f.GetValue(null)).OfType<OpCode>().ToDictionary(o => o.Value);

        // Calls and method handles, the latter being how a query's expression names a property.
        public static IEnumerable<MethodBase> In(MethodBase method)
        {
            var body = method.GetMethodBody()?.GetILAsByteArray() ?? [];
            var typeArguments = method.DeclaringType?.GetGenericArguments();
            var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
            for (var at = 0; at < body.Length;)
            {
                var code = body[at] == 0xFE ? OpCodesByValue[(short)(0xFE00 | body[at + 1])] : OpCodesByValue[body[at]];
                at += code.Size;
                if (code.OperandType is OperandType.InlineMethod or OperandType.InlineTok
                    && method.Module.ResolveMember(BitConverter.ToInt32(body, at), typeArguments, methodArguments) is MethodBase called)
                {
                    yield return called;
                }

                at += code.OperandType switch
                {
                    OperandType.InlineNone => 0,
                    OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                    OperandType.InlineVar => 2,
                    OperandType.InlineI8 or OperandType.InlineR => 8,
                    OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(body, at),
                    _ => 4
                };
            }
        }
    }
}

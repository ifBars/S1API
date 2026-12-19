#if IL2CPPMELON
using System.Buffers.Binary;
using System.Reflection;
using System.Reflection.Emit;
using S1API.Entities;

namespace S1API.Tests.Entities;

public sealed class NPCConversationSenderWriteBarrierTests
{
    private const BindingFlags AnyDeclaredMemberFlags =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    [Fact]
    public void RefreshMessagingIconsAndHelpersDoNotCallGeneratedSenderCpblkSetter()
    {
        MethodInfo? refreshMethod = typeof(NPC).GetMethod(
            nameof(NPC.RefreshMessagingIcons),
            AnyDeclaredMemberFlags,
            binder: null,
            types: Type.EmptyTypes,
            modifiers: null);
        Assert.NotNull(refreshMethod);

        foreach (MethodInfo method in typeof(NPC).GetMethods(AnyDeclaredMemberFlags))
        {
            if (method.GetMethodBody() == null)
                continue;

            IReadOnlyList<MethodBase> calledMethods = GetCalledMethods(method);
            Assert.DoesNotContain(
                calledMethods,
                called => called.DeclaringType?.FullName == "Il2CppScheduleOne.Messaging.MSGConversation"
                    && called.Name == "set__sender");
        }
    }

    private static IReadOnlyList<MethodBase> GetCalledMethods(MethodBase method)
    {
        byte[] il = method.GetMethodBody()?.GetILAsByteArray()
            ?? throw new InvalidOperationException($"Method '{method.Name}' has no IL body.");

        var calls = new List<MethodBase>();
        int offset = 0;
        while (offset < il.Length)
        {
            OpCode opCode = ReadOpCode(il, ref offset);
            if (opCode == OpCodes.Call || opCode == OpCodes.Callvirt)
            {
                int token = BinaryPrimitives.ReadInt32LittleEndian(il.AsSpan(offset, 4));
                MethodBase? resolved = method.Module.ResolveMethod(
                    token,
                    method.DeclaringType?.GetGenericArguments(),
                    method.IsGenericMethod ? method.GetGenericArguments() : null);
                if (resolved != null)
                    calls.Add(resolved);
            }

            offset += GetOperandSize(opCode, il, offset);
        }

        return calls;
    }

    private static readonly OpCode[] SingleByteOpCodes = BuildOpCodeTable(twoByte: false);
    private static readonly OpCode[] TwoByteOpCodes = BuildOpCodeTable(twoByte: true);

    private static OpCode[] BuildOpCodeTable(bool twoByte)
    {
        var table = new OpCode[256];
        foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.GetValue(null) is not OpCode opCode)
                continue;
            ushort value = unchecked((ushort)opCode.Value);
            if (twoByte && value >= 0xFE00)
                table[value & 0xFF] = opCode;
            else if (!twoByte && value < 0x100)
                table[value] = opCode;
        }
        return table;
    }

    private static OpCode ReadOpCode(byte[] il, ref int offset)
    {
        byte code = il[offset++];
        return code == 0xFE ? TwoByteOpCodes[il[offset++]] : SingleByteOpCodes[code];
    }

    private static int GetOperandSize(OpCode opCode, byte[] il, int offset) =>
        opCode.OperandType switch
        {
            OperandType.InlineNone => 0,
            OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
            OperandType.InlineVar => 2,
            OperandType.InlineBrTarget or OperandType.InlineField or OperandType.InlineI
                or OperandType.InlineMethod or OperandType.InlineSig or OperandType.InlineString
                or OperandType.InlineTok or OperandType.InlineType or OperandType.ShortInlineR => 4,
            OperandType.InlineI8 or OperandType.InlineR => 8,
            OperandType.InlineSwitch => 4 + (BinaryPrimitives.ReadInt32LittleEndian(il.AsSpan(offset, 4)) * 4),
            _ => throw new NotSupportedException($"Unsupported operand type '{opCode.OperandType}' for '{opCode}'.")
        };
}
#endif

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace SecondLight.Core.Tests.Architecture;

/// <summary>The types a method body names (its locals, its catch types, every token its IL names), and those a generic parameter list names.</summary>
internal static class BodyWalk
{
    private enum Operand
    {
        None = 0,
        One = 1,
        Two = 2,
        Four = 4,
        Eight = 8,
        Token = -1,
        Switch = -2,
    }

    /// <summary>Adds every type <paramref name="body"/> names to <paramref name="found"/>.</summary>
    public static void Walk(MetadataReader reader, MethodBodyBlock body, HandleTypes found)
    {
        if (!body.LocalSignature.IsNil)
        {
            _ = reader.GetStandaloneSignature(body.LocalSignature).DecodeLocalSignature(found.Signatures, null);
        }

        foreach (ExceptionRegion region in body.ExceptionRegions)
        {
            found.Entity(region.CatchType);
        }

        BlobReader il = body.GetILReader();
        while (il.RemainingBytes > 0)
        {
            int code = il.ReadByte();
            if (code == 0xFE)
            {
                code = 0xFE00 | il.ReadByte();
            }

            Operand operand = OperandOf(code);
            if (operand == Operand.Token)
            {
                found.Entity(MetadataTokens.EntityHandle(il.ReadInt32()));
            }
            else
            {
                int skipped = operand == Operand.Switch ? il.ReadInt32() * 4 : (int)operand;
                il.Offset += skipped;
            }
        }
    }

    /// <summary>Adds every type <paramref name="parameters"/>' constraints and attributes name to <paramref name="found"/>.</summary>
    public static void GenericParameters(MetadataReader reader, GenericParameterHandleCollection parameters, HandleTypes found)
    {
        foreach (GenericParameter parameter in parameters.Select(reader.GetGenericParameter))
        {
            found.Attributes(parameter.GetCustomAttributes());
            foreach (GenericParameterConstraintHandle constraint in parameter.GetConstraints())
            {
                found.Entity(reader.GetGenericParameterConstraint(constraint).Type);
            }
        }
    }

    // The operand each opcode carries (ECMA-335, Partition III): one-byte opcodes by value, two-byte ones as 0xFExx. A string
    // (ldstr, 0x72) is skipped as four bytes: it names no member.
    private static Operand OperandOf(int code) => code switch
    {
        (>= 0x0E and <= 0x13) or 0x1F or (>= 0x2B and <= 0x37) or 0xDE or 0xFE12 or 0xFE19 => Operand.One,
        >= 0xFE09 and <= 0xFE0E => Operand.Two,
        0x20 or 0x22 or (>= 0x38 and <= 0x44) or 0x72 or 0xDD => Operand.Four,
        0x21 or 0x23 => Operand.Eight,
        0x45 => Operand.Switch,
        0x27 or 0x28 or 0x29 or 0x6F or 0x70 or 0x71 or 0x73 or 0x74 or 0x75 or 0x79 or 0x7B or 0x7C or 0x7D or 0x7E or 0x7F or 0x80 or 0x81
            or 0x8C or 0x8D or 0x8F or 0xA3 or 0xA4 or 0xA5 or 0xC2 or 0xC6 or 0xD0 or 0xFE06 or 0xFE07 or 0xFE15 or 0xFE16 or 0xFE1C => Operand.Token,
        _ => Operand.None,
    };
}

using System.Reflection;
using System.Reflection.Emit;

namespace DataStudio;

/// <summary>Reads compiled method bodies, for the conventions a source scan cannot hold.</summary>
internal static class IlCode
{
    /// <summary>Every member a type declares itself.</summary>
    public const BindingFlags Declared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<short, OpCode> ByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(static field => (OpCode) field.GetValue(null)!)
        .GroupBy(static code => code.Value)
        .ToDictionary(static group => group.Key, static group => group.First());

    /// <summary>Every method and constructor the types declare, compiler-generated ones included when their types are given.</summary>
    public static IEnumerable<MethodBase> MethodsOf(IEnumerable<Type> types) =>
        types.SelectMany(static x => x.GetMethods(Declared).Cast<MethodBase>().Concat(x.GetConstructors(Declared)));

    /// <summary>The opcode at <paramref name="position" />, which moves to its operand.</summary>
    public static OpCode OpCodeAt(byte[] il, ref int position)
    {
        short value = il[position] == 0xFE && position + 1 < il.Length ? unchecked((short) (0xFE00 | il[++position])) : il[position];
        position++;

        return ByValue[value];
    }

    /// <summary>Each instruction of a method's body, with its operand when that is four bytes long (a token is) and zero otherwise; nothing for a method with no body.</summary>
    public static IEnumerable<(OpCode Code, int Operand)> Instructions(MethodBase method)
    {
        if (method.GetMethodBody()?.GetILAsByteArray() is not { } il)
        {
            yield break;
        }

        int position = 0;

        while (position < il.Length)
        {
            OpCode code = OpCodeAt(il, ref position);
            int size = code.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, position)),
                _ => 4,
            };

            yield return (code, size == 4 ? BitConverter.ToInt32(il, position) : 0);
            position += size;
        }
    }

    /// <summary>Whether an instruction's operand is the token of a type, a field or a method.</summary>
    public static bool NamesAMember(OpCode code) =>
        code.OperandType is OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok;

    /// <summary>Whether an instruction calls a method, constructs with it or takes a delegate to it.</summary>
    public static bool Reaches(OpCode code) =>
        code == OpCodes.Call || code == OpCodes.Callvirt || code == OpCodes.Newobj || code == OpCodes.Ldftn || code == OpCodes.Ldvirtftn;

    /// <summary>The member a token in <paramref name="method" />'s body names, or <see langword="null" /> when it cannot be resolved there.</summary>
    public static MemberInfo? MemberAt(MethodBase method, int token)
    {
        try
        {
            return method.Module.ResolveMember(
                token,
                method.DeclaringType is { IsGenericType: true } owner ? owner.GetGenericArguments() : null,
                method.IsGenericMethod ? method.GetGenericArguments() : null);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or BadImageFormatException or MissingMemberException)
        {
            return null;
        }
    }

    /// <summary>
    /// The methods and constructors a method's body reaches (<see cref="Reaches" />), in the order its IL does. A token that cannot be resolved is added to
    /// <paramref name="unresolved" />: a call a scan cannot judge is for the test to fail on, never to skip.
    /// </summary>
    /// <param name="method">The method to read.</param>
    /// <param name="unresolved">Receives what could not be resolved.</param>
    /// <param name="namedByToken">Whether a method an <c>ldtoken</c> names counts too, which is how an expression tree names the one it calls.</param>
    public static IEnumerable<MethodBase> Calls(MethodBase method, List<string> unresolved, bool namedByToken = false)
    {
        foreach ((OpCode code, int token) in Instructions(method))
        {
            if (!Reaches(code) && !(namedByToken && code == OpCodes.Ldtoken))
            {
                continue;
            }

            switch (MemberAt(method, token))
            {
                case null:
                    unresolved.Add($"{method.DeclaringType?.FullName}.{method.Name}: {code.Name} 0x{token:x8}");
                    break;
                case MethodBase called:
                    yield return called;
                    break;
            }
        }
    }

    /// <summary>The type a nested (or compiler-generated) type is declared in, all the way out.</summary>
    public static Type Outermost(Type type)
    {
        while (type.DeclaringType is { } outer)
        {
            type = outer;
        }

        return type;
    }
}

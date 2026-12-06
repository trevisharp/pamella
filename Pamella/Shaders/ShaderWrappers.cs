/* Author:  Leonardo Trevisan Silio
 * Date:    18/11/2026
 */
using System;
using System.Linq;
using System.Reflection;

using Radiance;

namespace Pamella;

/// <summary>
/// Builds the function that adds the spatial parameters to a shader.
/// </summary>
public interface IShaderWrapperFactory
{
    Delegate Wrap(Delegate original);
}

/// <summary>
/// Builds wrappers from generic functions written once for each parameter count.
/// </summary>
public sealed class GenericShaderWrapperFactory : IShaderWrapperFactory
{
    static readonly MethodInfo[] builders = typeof(GenericShaderWrapperFactory)
        .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
        .Where(method => method.Name == nameof(Build))
        .OrderBy(method => method.GetGenericArguments().Length)
        .ToArray();

    public Delegate Wrap(Delegate original)
    {
        var types = original.GetType().IsGenericType
            ? original.GetType().GetGenericArguments()
            : Type.EmptyTypes;

        if (types.Length == 0)
            return Build((Action)original);

        return (Delegate)builders[types.Length]
            .MakeGenericMethod(types)
            .Invoke(null, [ original ]);
    }

    static void Run(val pmX, val pmY, val pmW, val pmH, val pmZ, Action body)
    {
        ShaderScope.Begin(pmX, pmY, pmW, pmH, pmZ);
        try { body(); }
        finally { ShaderScope.End(); }
    }

    static Action<val, val, val, val, val> Build(Action o)
        => (pmX, pmY, pmW, pmH, pmZ) => Run(pmX, pmY, pmW, pmH, pmZ, o);

    static Action<T1, val, val, val, val, val> Build<T1>(Action<T1> o)
        => (a1, pmX, pmY, pmW, pmH, pmZ) => Run(pmX, pmY, pmW, pmH, pmZ, () => o(a1));

    static Action<T1, T2, val, val, val, val, val> Build<T1, T2>(Action<T1, T2> o)
        => (a1, a2, pmX, pmY, pmW, pmH, pmZ) => Run(pmX, pmY, pmW, pmH, pmZ, () => o(a1, a2));

    static Action<T1, T2, T3, val, val, val, val, val> Build<T1, T2, T3>(Action<T1, T2, T3> o)
        => (a1, a2, a3, pmX, pmY, pmW, pmH, pmZ) => Run(pmX, pmY, pmW, pmH, pmZ, () => o(a1, a2, a3));

    static Action<T1, T2, T3, T4, val, val, val, val, val> Build<T1, T2, T3, T4>(Action<T1, T2, T3, T4> o)
        => (a1, a2, a3, a4, pmX, pmY, pmW, pmH, pmZ) => Run(pmX, pmY, pmW, pmH, pmZ, () => o(a1, a2, a3, a4));

    static Action<T1, T2, T3, T4, T5, val, val, val, val, val> Build<T1, T2, T3, T4, T5>(Action<T1, T2, T3, T4, T5> o)
        => (a1, a2, a3, a4, a5, pmX, pmY, pmW, pmH, pmZ) => Run(pmX, pmY, pmW, pmH, pmZ, () => o(a1, a2, a3, a4, a5));

    static Action<T1, T2, T3, T4, T5, T6, val, val, val, val, val> Build<T1, T2, T3, T4, T5, T6>(Action<T1, T2, T3, T4, T5, T6> o)
        => (a1, a2, a3, a4, a5, a6, pmX, pmY, pmW, pmH, pmZ) => Run(pmX, pmY, pmW, pmH, pmZ, () => o(a1, a2, a3, a4, a5, a6));

    static Action<T1, T2, T3, T4, T5, T6, T7, val, val, val, val, val> Build<T1, T2, T3, T4, T5, T6, T7>(Action<T1, T2, T3, T4, T5, T6, T7> o)
        => (a1, a2, a3, a4, a5, a6, a7, pmX, pmY, pmW, pmH, pmZ) => Run(pmX, pmY, pmW, pmH, pmZ, () => o(a1, a2, a3, a4, a5, a6, a7));

    static Action<T1, T2, T3, T4, T5, T6, T7, T8, val, val, val, val, val> Build<T1, T2, T3, T4, T5, T6, T7, T8>(Action<T1, T2, T3, T4, T5, T6, T7, T8> o)
        => (a1, a2, a3, a4, a5, a6, a7, a8, pmX, pmY, pmW, pmH, pmZ) => Run(pmX, pmY, pmW, pmH, pmZ, () => o(a1, a2, a3, a4, a5, a6, a7, a8));

    static Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, val, val, val, val, val> Build<T1, T2, T3, T4, T5, T6, T7, T8, T9>(Action<T1, T2, T3, T4, T5, T6, T7, T8, T9> o)
        => (a1, a2, a3, a4, a5, a6, a7, a8, a9, pmX, pmY, pmW, pmH, pmZ) => Run(pmX, pmY, pmW, pmH, pmZ, () => o(a1, a2, a3, a4, a5, a6, a7, a8, a9));

    static Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, val, val, val, val, val> Build<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> o)
        => (a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, pmX, pmY, pmW, pmH, pmZ) => Run(pmX, pmY, pmW, pmH, pmZ, () => o(a1, a2, a3, a4, a5, a6, a7, a8, a9, a10));

    static Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, val, val, val, val, val> Build<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> o)
        => (a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11, pmX, pmY, pmW, pmH, pmZ) => Run(pmX, pmY, pmW, pmH, pmZ, () => o(a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11));
}

/// <summary>
/// Builds a function that receives more values after the arguments of a shader and prepares them before it runs.
/// </summary>
static class ShaderComposer
{
    static readonly MethodInfo[] composers = typeof(ShaderComposer)
        .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
        .Where(method => method.Name == nameof(Compose) && method.IsGenericMethodDefinition)
        .OrderBy(method => method.GetGenericArguments().Length)
        .ToArray();

    /// <summary>
    /// Get a function with the arguments of the shader followed by the values of a shape.
    /// </summary>
    public static Delegate Compose(Delegate original, ShapeDefinition shape)
        => Compose(original, shape.Count, shape.Apply);

    /// <summary>
    /// Get a function with the arguments of the shader followed by the shift used by place().
    /// </summary>
    public static Delegate Shift(Delegate original)
        => Compose(original, 2, values => ShaderScope.Shift = Radiance.Utils.vec((val)values[0], (val)values[1]));

    static Delegate Compose(Delegate original, int extra, Action<object[]> prepare)
    {
        var types = original.GetType().IsGenericType
            ? original.GetType().GetGenericArguments()
            : Type.EmptyTypes;
        var all = types.Concat(Enumerable.Repeat(typeof(val), extra)).ToArray();
        return (Delegate)composers[all.Length - 1]
            .MakeGenericMethod(all)
            .Invoke(null, [ original, types.Length, prepare ]);
    }

    static void Run(Delegate original, int count, Action<object[]> prepare, object[] values)
    {
        prepare(values[count..]);
        original.DynamicInvoke(values[..count]);
    }

    static Action<T1> Compose<T1>(Delegate o, int count, Action<object[]> prepare)
        => (a1) => Run(o, count, prepare, [ a1 ]);

    static Action<T1, T2> Compose<T1, T2>(Delegate o, int count, Action<object[]> prepare)
        => (a1, a2) => Run(o, count, prepare, [ a1, a2 ]);

    static Action<T1, T2, T3> Compose<T1, T2, T3>(Delegate o, int count, Action<object[]> prepare)
        => (a1, a2, a3) => Run(o, count, prepare, [ a1, a2, a3 ]);

    static Action<T1, T2, T3, T4> Compose<T1, T2, T3, T4>(Delegate o, int count, Action<object[]> prepare)
        => (a1, a2, a3, a4) => Run(o, count, prepare, [ a1, a2, a3, a4 ]);

    static Action<T1, T2, T3, T4, T5> Compose<T1, T2, T3, T4, T5>(Delegate o, int count, Action<object[]> prepare)
        => (a1, a2, a3, a4, a5) => Run(o, count, prepare, [ a1, a2, a3, a4, a5 ]);

    static Action<T1, T2, T3, T4, T5, T6> Compose<T1, T2, T3, T4, T5, T6>(Delegate o, int count, Action<object[]> prepare)
        => (a1, a2, a3, a4, a5, a6) => Run(o, count, prepare, [ a1, a2, a3, a4, a5, a6 ]);

    static Action<T1, T2, T3, T4, T5, T6, T7> Compose<T1, T2, T3, T4, T5, T6, T7>(Delegate o, int count, Action<object[]> prepare)
        => (a1, a2, a3, a4, a5, a6, a7) => Run(o, count, prepare, [ a1, a2, a3, a4, a5, a6, a7 ]);

    static Action<T1, T2, T3, T4, T5, T6, T7, T8> Compose<T1, T2, T3, T4, T5, T6, T7, T8>(Delegate o, int count, Action<object[]> prepare)
        => (a1, a2, a3, a4, a5, a6, a7, a8) => Run(o, count, prepare, [ a1, a2, a3, a4, a5, a6, a7, a8 ]);

    static Action<T1, T2, T3, T4, T5, T6, T7, T8, T9> Compose<T1, T2, T3, T4, T5, T6, T7, T8, T9>(Delegate o, int count, Action<object[]> prepare)
        => (a1, a2, a3, a4, a5, a6, a7, a8, a9) => Run(o, count, prepare, [ a1, a2, a3, a4, a5, a6, a7, a8, a9 ]);

    static Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> Compose<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(Delegate o, int count, Action<object[]> prepare)
        => (a1, a2, a3, a4, a5, a6, a7, a8, a9, a10) => Run(o, count, prepare, [ a1, a2, a3, a4, a5, a6, a7, a8, a9, a10 ]);

    static Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> Compose<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(Delegate o, int count, Action<object[]> prepare)
        => (a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11) => Run(o, count, prepare, [ a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11 ]);

    static Action<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> Compose<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(Delegate o, int count, Action<object[]> prepare)
        => (a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11, a12) => Run(o, count, prepare, [ a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11, a12 ]);
}

/* Author:  Leonardo Trevisan Silio
 * Date:    06/12/2026
 */
using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;

using Blindness.Bind;

namespace Pamella;

/// <summary>
/// Represents a part of a shader that a view exposes, called inside the body of its shaders.
/// </summary>
public delegate void SubShader();

/// <summary>
/// Represents a part of a shader that a view exposes, called inside the body of its shaders.
/// </summary>
public delegate void SubShader<in T1>(T1 a1);

/// <summary>
/// Represents a part of a shader that a view exposes, called inside the body of its shaders.
/// </summary>
public delegate void SubShader<in T1, in T2>(T1 a1, T2 a2);

/// <summary>
/// Represents a part of a shader that a view exposes, called inside the body of its shaders.
/// </summary>
public delegate void SubShader<in T1, in T2, in T3>(T1 a1, T2 a2, T3 a3);

/// <summary>
/// Represents a part of a shader that a view exposes, called inside the body of its shaders.
/// </summary>
public delegate void SubShader<in T1, in T2, in T3, in T4>(T1 a1, T2 a2, T3 a3, T4 a4);

/// <summary>
/// Represents a part of a shader that a view exposes, called inside the body of its shaders.
/// </summary>
public delegate void SubShader<in T1, in T2, in T3, in T4, in T5>(T1 a1, T2 a2, T3 a3, T4 a4, T5 a5);

/// <summary>
/// Represents a part of a shader that a view exposes, called inside the body of its shaders.
/// </summary>
public delegate void SubShader<in T1, in T2, in T3, in T4, in T5, in T6>(T1 a1, T2 a2, T3 a3, T4 a4, T5 a5, T6 a6);

/// <summary>
/// Represents the variants of a shader that calls the sub shaders of its view, one for each set of sub
/// shaders it called.
/// </summary>
sealed class SubShaderFamily
{
    static readonly Dictionary<(MethodInfo, Type), SubShaderFamily> families = [];
    static readonly Dictionary<Type, PropertyInfo[]> found = [];

    readonly MethodInfo method;
    readonly PropertyInfo[] all;
    readonly Dictionary<string, ShaderDefinition> variants = [];
    PropertyInfo[] called;

    SubShaderFamily(Delegate function)
    {
        method = function.Method;
        all = Properties(View(function).GetType());
        Template = ShaderDefinition.Variant(function, null);
    }

    /// <summary>
    /// Get the definition used only for the layout of the arguments.
    /// </summary>
    public ShaderDefinition Template { get; }

    /// <summary>
    /// Get if a shader holds only its view, to read its sub shaders.
    /// </summary>
    public static bool Holds(Delegate function)
        => View(function) is not null;

    public static SubShaderFamily For(Delegate function)
    {
        var key = (function.Method, View(function).GetType());
        if (!families.TryGetValue(key, out var family))
            families[key] = family = new SubShaderFamily(function);
        return family;
    }

    public static void Clear() => families.Clear();

    /// <summary>
    /// Get the variant for the sub shaders the view has now. Reading them is tracked by the caller.
    /// </summary>
    public ShaderDefinition Current(Delegate function)
    {
        var view = View(function);
        var key = string.Join(";", (called ?? all).Select(property => Identity(property, property.GetValue(view))));
        if (!variants.TryGetValue(key, out var definition))
            variants[key] = definition = ShaderDefinition.Variant(function, reads => Learn(view, reads));
        return definition;
    }

    void Learn(object view, HashSet<INotifyBox> reads)
    {
        var boxes = all.ToDictionary(property => property, property => Box(view, property));
        HashSet<INotifyBox> allowed = [ ..boxes.Values ];
        foreach (var box in boxes.Values)
            BoxTracker.Track(() => Blindness.Bind.Boxes.Box.Open(box), allowed);

        if (!reads.IsSubsetOf(allowed))
            throw new InvalidOperationException(
                $"The shader {method.Name} reads a property of {view.GetType().Name} that is not a SubShader. Send the values as arguments.");

        called ??= all.Where(property => reads.Contains(boxes[property])).ToArray();
    }

    /// <summary>
    /// Get the view a shader holds, directly or as the only field its body reads from a closure.
    /// </summary>
    static ViewNode View(Delegate function)
    {
        var target = function.Target;
        if (target is null or ViewNode)
            return target as ViewNode;

        var type = target.GetType();
        var self = type.GetField("<>4__this", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (self?.GetValue(target) is not ViewNode view)
            return null;

        var code = function.Method.GetMethodBody()?.GetILAsByteArray() ?? [];
        for (int i = 0; i + 4 < code.Length; i++)
        {
            if (code[i] is not (0x7B or 0x7C or 0x7D))
                continue;

            FieldInfo field;
            try { field = function.Method.Module.ResolveField(BitConverter.ToInt32(code, i + 1)); }
            catch (ArgumentException) { continue; }

            if (field.DeclaringType == type && field != self)
                return null;
        }
        return view;
    }

    static string Identity(PropertyInfo property, object value)
    {
        if (value is not Delegate sub)
            return "-";

        if (!ShaderDefinition.CapturesNothing(sub))
            throw new InvalidOperationException(
                $"The sub shader {property.Name} captures a variable. Send the values as arguments.");

        return $"{sub.Method.Module.ModuleVersionId}:{sub.Method.MetadataToken}";
    }

    static INotifyBox Box(object view, PropertyInfo property)
    {
        var dictionary = Binding.Get(view).Dictionary;
        return (INotifyBox)dictionary.GetType()
            .GetMethod(nameof(dictionary.GetOrCreate))
            .MakeGenericMethod(property.PropertyType)
            .Invoke(dictionary, [ property.Name ]);
    }

    static PropertyInfo[] Properties(Type type)
    {
        if (!found.TryGetValue(type, out var properties))
            found[type] = properties = type.GetInterfaces()
                .SelectMany(face => face.GetProperties())
                .Where(property => property.PropertyType.Namespace == "Pamella"
                    && property.PropertyType.Name.Split('`')[0] == nameof(SubShader))
                .GroupBy(property => property.Name)
                .Select(group => group.First())
                .ToArray();
        return properties;
    }
}

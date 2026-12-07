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
/// Represents the variants of a shader that calls the shader properties of its view, one for each set of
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
                $"The shader {method.Name} reads a property of {view.GetType().Name} that is not a shader. Send the values as arguments.");

        called ??= all.Where(property => reads.Contains(boxes[property])).ToArray();
    }

    /// <summary>
    /// Get the view a shader holds, directly or from a closure whose body reads only the view and the shaders
    /// of its properties.
    /// </summary>
    static ViewNode View(Delegate function)
    {
        var target = function.Target;
        if (target is null or ViewNode)
            return target as ViewNode;

        var type = target.GetType();
        var self = type.GetField("<>4__this", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var view = self?.GetValue(target) as ViewNode;

        var code = function.Method.GetMethodBody()?.GetILAsByteArray() ?? [];
        for (int i = 0; i + 4 < code.Length; i++)
        {
            if (code[i] is not (0x7B or 0x7C or 0x7D))
                continue;

            FieldInfo field;
            try { field = function.Method.Module.ResolveField(BitConverter.ToInt32(code, i + 1)); }
            catch (ArgumentException) { continue; }

            if (field.DeclaringType != type || field == self)
                continue;

            if (field.GetValue(target) is not PropertyShader shader || view is not null && shader.View != view)
                return null;
            view = shader.View;
        }
        return view;
    }

    static string Identity(PropertyInfo property, object value)
    {
        if (value is not Delegate shader)
            return "-";

        var method = (shader.Target as ShaderApplication ?? (shader.Target as PropertyShader)?.Current())?.Method
            ?? throw new InvalidOperationException($"The shader {property.Name} needs to be created by shader(...).");
        return $"{method.Module.ModuleVersionId}:{method.MetadataToken}";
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
                    && property.PropertyType.Name.Split('`')[0] == nameof(Shader))
                .GroupBy(property => property.Name)
                .Select(group => group.First())
                .ToArray();
        return properties;
    }
}

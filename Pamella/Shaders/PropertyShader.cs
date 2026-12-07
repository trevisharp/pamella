/* Author:  Leonardo Trevisan Silio
 * Date:    06/12/2026
 */
using System;
using System.Linq;
using System.Dynamic;

using Blindness.Bind;
using Blindness.Bind.Boxes;
using Radiance.Contexts;

namespace Pamella;

/// <summary>
/// Represents a shader read from a property of a view on each call, with the arguments given before.
/// </summary>
sealed class PropertyShader : DrawingResource
{
    readonly object box;
    readonly string name;
    readonly ShaderApplication fallback;
    readonly object[] curried;

    PropertyShader(ViewNode view, object box, string name, ShaderApplication fallback, object[] curried)
    {
        View = view;
        this.box = box;
        this.name = name;
        this.fallback = fallback;
        this.curried = curried;
    }

    /// <summary>
    /// Get the view that owns the property.
    /// </summary>
    public ViewNode View { get; }

    /// <summary>
    /// Get the shader of a property of the view in Design, or null when the expression is not one.
    /// </summary>
    public static PropertyShader From(string expression, ShaderApplication fallback)
    {
        var view = ViewNode.Owner;
        if (view is null || expression is null)
            return null;

        var name = expression.StartsWith("this.") ? expression[5..] : expression;
        var property = view.GetType().GetInterfaces()
            .SelectMany(face => face.GetProperties())
            .FirstOrDefault(property => property.Name == name);
        if (property is null || !typeof(Delegate).IsAssignableFrom(property.PropertyType))
            return null;

        var dictionary = Binding.Get(view).Dictionary;
        var typed = dictionary.GetType()
            .GetMethod(nameof(dictionary.GetOrCreate))
            .MakeGenericMethod(property.PropertyType)
            .Invoke(dictionary, [ name ]);
        return new PropertyShader(view, typed, name, fallback, []);
    }

    /// <summary>
    /// Get the shader the property has now, with the arguments given before.
    /// </summary>
    public ShaderApplication Current()
    {
        var shader = Box.Open(box) switch
        {
            null => fallback,
            Delegate function => function.Target as ShaderApplication
                ?? (function.Target as PropertyShader)?.Current(),
            var other => other as ShaderApplication
        } ?? throw new InvalidOperationException($"The property {name} has no shader created by shader(...).");
        return curried.Length == 0 ? shader : shader.Curry(curried);
    }

    protected override string Family => "Shader";

    protected internal override string Check(Type[] arguments)
        => Current().Check(arguments);

    protected override void Run(object[] args)
        => Invoke(args);

    public override bool TryInvoke(InvokeBinder binder, object[] args, out object result)
    {
        result = Invoke(args);
        return true;
    }

    object Invoke(object[] args)
    {
        if (RenderContext.GetContext() is not null)
        {
            Current().TryInvoke(null, args, out var direct);
            return direct;
        }

        var next = new PropertyShader(View, box, name, fallback, [ ..curried, ..args ]);
        if (PaintList.Current is null)
            return next;

        return Current().Apply(args) is null ? null : next;
    }
}

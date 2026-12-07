/* Author:  Leonardo Trevisan Silio
 * Date:    18/11/2026
 */
using System;
using System.Linq;
using System.Dynamic;
using System.Reflection;
using System.Collections.Generic;

using Blindness.Bind;
using Radiance;
using Radiance.Bufferings;
using Radiance.Contexts;
using Radiance.Primitives;
using Radiance.Shaders;

namespace Pamella;

/// <summary>
/// Represents the shaders with the same generated code. They share programs and batches.
/// </summary>
sealed class CanonicalShader(Delegate wrapped)
{
    static readonly Dictionary<string, CanonicalShader> known = [];

    public Render Render { get; } = new(wrapped);

    public static CanonicalShader Get(string code, Delegate wrapped)
    {
        if (!known.TryGetValue(code, out var shader))
            known[code] = shader = new CanonicalShader(wrapped);
        return shader;
    }

    public static int Count => known.Count;

    public static void Clear() => known.Clear();
}

/// <summary>
/// Represents a shader function and the layout of its public arguments.
/// </summary>
sealed class ShaderDefinition
{
    static readonly Dictionary<MethodInfo, ShaderDefinition> definitions = [];

    /// <summary>
    /// Get or set the strategy used to add the spatial parameters.
    /// </summary>
    public static IShaderWrapperFactory Wrappers { get; set; } = new GenericShaderWrapperFactory();

    readonly Delegate original;
    readonly Delegate wrapped;
    readonly Dictionary<ShapeDefinition, ShaderDefinition> shaped = [];
    ShaderDefinition shifted;
    Action<HashSet<INotifyBox>> learn;
    Render direct;
    CanonicalShader canonical;

    /// <summary>
    /// For each public component, gets if it receives a texture.
    /// </summary>
    public bool[] TextureSlots { get; }

    /// <summary>
    /// The floats of the view after the arguments: center, size and depth.
    /// </summary>
    public const int ViewFloats = 5;

    public int FloatCount { get; }
    public MethodInfo Method => original.Method;
    public Render Direct => direct ??= new Render(original);

    /// <summary>
    /// Get the definition that receives the shift of a text or a canvas draw after the arguments.
    /// </summary>
    public ShaderDefinition Shifted => shifted ??= new ShaderDefinition(ShaderComposer.Shift(original)) { learn = learn };

    ShaderDefinition(Delegate function)
    {
        original = function;
        wrapped = Wrappers.Wrap(function);

        List<bool> slots = [];
        foreach (var parameter in function.Method.GetParameters())
        {
            var type = parameter.ParameterType;
            var size = type == typeof(vec2) ? 2
                : type == typeof(vec3) ? 3
                : type == typeof(vec4) ? 4
                : 1;
            for (int i = 0; i < size; i++)
                slots.Add(type == typeof(img));
        }

        TextureSlots = [ ..slots ];
        FloatCount = slots.Count(isTexture => !isTexture);
    }

    /// <summary>
    /// Get the definition of a function that captures nothing.
    /// </summary>
    public static ShaderDefinition For(Delegate function)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        if (!CapturesNothing(function))
            throw new InvalidOperationException(
                $"The shader {function.Method.Name} captures a variable. Send the values as arguments.");

        if (!definitions.TryGetValue(function.Method, out var definition))
            definitions[function.Method] = definition = new ShaderDefinition(function);
        return definition;
    }

    /// <summary>
    /// Get a definition of a shader that reads the sub shaders of its view. The boxes read while it is
    /// generated go to learn.
    /// </summary>
    public static ShaderDefinition Variant(Delegate function, Action<HashSet<INotifyBox>> learn)
        => new(function) { learn = learn };

    public static void Clear()
    {
        definitions.Clear();
        SubShaderFamily.Clear();
    }

    /// <summary>
    /// Get the definition that moves the points with a shape before this shader.
    /// </summary>
    public ShaderDefinition With(ShapeDefinition shape)
    {
        if (!shaped.TryGetValue(shape, out var definition))
            shaped[shape] = definition = new ShaderDefinition(ShaderComposer.Compose(original, shape)) { learn = learn };
        return definition;
    }

    /// <summary>
    /// Get the draw of a shader over a polygon. A shape becomes its geometry, and its values follow the floats.
    /// </summary>
    public (ShaderDefinition Definition, Polygon Polygon, float[] Floats) Over(Polygon polygon, float[] floats)
    {
        if (polygon is not ParametricPolygon parametric)
            return (this, polygon, floats);

        return (With(parametric.Shape), parametric.Shape.Geometry, [ ..floats, ..parametric.Values ]);
    }

    /// <summary>
    /// Get if a delegate does not hold data of its creation.
    /// </summary>
    public static bool CapturesNothing(Delegate function)
        => function.Target is null || function.Target.GetType()
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Length == 0;

    /// <summary>
    /// Find the shared shader of this definition. Needs to run on the render phase.
    /// </summary>
    public CanonicalShader Resolve(Polygon polygon, object[] textures)
    {
        if (canonical is not null)
            return canonical;

        var args = new object[TextureSlots.Length + 1 + ViewFloats];
        args[0] = polygon;
        int textureIndex = 0;
        for (int i = 0; i < TextureSlots.Length; i++)
            args[i + 1] = TextureSlots[i] ? textures[textureIndex++] : Buffers.Create(0f);
        for (int i = 0; i < ViewFloats; i++)
            args[TextureSlots.Length + 1 + i] = Buffers.Create(0f);

        ShaderScope.Dry = true;
        ShaderScope.Captured = null;
        try
        {
            HashSet<INotifyBox> reads = [];
            BoxTracker.Track(() => new Render(wrapped).TryInvoke(null, args, out _), reads);
            if (learn is not null)
                learn(reads);
            else if (reads.Count > 0)
                throw new InvalidOperationException("A shader read a property while it was generated. Send the values as arguments.");
            return canonical = CanonicalShader.Get(ShaderScope.Captured ?? "", wrapped);
        }
        finally
        {
            ShaderScope.Dry = false;
            ShaderScope.Captured = null;
        }
    }
}

/// <summary>
/// Represents a shader with some of its arguments already defined.
/// </summary>
sealed class ShaderApplication : DrawingResource
{
    static readonly object empty = Radiance.Utils.skip;

    readonly ShaderDefinition definition;
    readonly SubShaderFamily family;
    readonly Delegate function;
    readonly object[] slots;

    public ShaderApplication(ShaderDefinition definition)
    {
        this.definition = definition;
        slots = new object[definition.TextureSlots.Length + 1];
        Array.Fill(slots, empty);
    }

    public ShaderApplication(SubShaderFamily family, Delegate function) : this(family.Template)
    {
        this.family = family;
        this.function = function;
    }

    ShaderApplication(ShaderApplication source, object[] slots)
    {
        definition = source.definition;
        family = source.family;
        function = source.function;
        this.slots = slots;
    }

    /// <summary>
    /// Get the definition to draw, the variant for the sub shaders of the view when it reads them.
    /// </summary>
    public ShaderDefinition Current => family?.Current(function) ?? definition;

    /// <summary>
    /// Get the function that created this shader.
    /// </summary>
    public MethodInfo Method => definition.Method;

    protected override string Family => "Shader";

    protected internal override string Check(Type[] arguments)
    {
        var free = Enumerable.Range(0, slots.Length)
            .Where(slot => slots[slot] == empty)
            .Select(slot => slot == 0 ? "Polygon" : definition.TextureSlots[slot - 1] ? "texture" : "float");
        var wanted = arguments.SelectMany(Kinds);
        if (free.SequenceEqual(wanted))
            return null;

        return slots[0] == empty && arguments.All(Inner) && free.Skip(1).SequenceEqual(wanted)
            ? null
            : $"expects ({string.Join(", ", free)})";
    }

    /// <summary>
    /// Get if a type is a value of a shader, so the shader is called inside another with the polygon implied.
    /// </summary>
    static bool Inner(Type type)
        => typeof(ShaderObject).IsAssignableFrom(type);

    static string[] Kinds(Type type)
    {
        if (type == typeof(Polygon) || type == typeof(TextRun) || type == typeof(string))
            return [ "Polygon" ];
        if (type == typeof(Vec2))
            return [ "float", "float" ];
        if (type == typeof(Vec3))
            return [ "float", "float", "float" ];
        if (type == typeof(Vec4))
            return [ "float", "float", "float", "float" ];
        if (type == typeof(float) || type == typeof(int) || type == typeof(double))
            return [ "float" ];
        if (type == typeof(vec2))
            return [ "float", "float" ];
        if (type == typeof(vec3))
            return [ "float", "float", "float" ];
        if (type == typeof(vec4))
            return [ "float", "float", "float", "float" ];
        if (type == typeof(val))
            return [ "float" ];
        return [ "texture" ];
    }

    protected override void Run(object[] args)
    {
        var inside = RenderContext.GetContext() is not null;
        if (!inside && (args.Any(arg => arg is ShaderObject) || args.Length == 0 && slots[0] == empty))
            throw new InvalidOperationException("A shader without its polygon can only be called inside another shader.");
        if (!inside && PaintList.Current is null)
            throw new InvalidOperationException("A shader can only be called inside Paint.");

        Apply(null, args);
    }

    public override bool TryInvoke(InvokeBinder binder, object[] args, out object result)
    {
        result = Apply(binder, args);
        return true;
    }

    /// <summary>
    /// Get this shader with some of its arguments given.
    /// </summary>
    internal ShaderApplication Curry(object[] args) => new(this, Fill(args));

    /// <summary>
    /// Run or curry this shader, as a call does.
    /// </summary>
    internal object Apply(object[] args) => Apply(null, args);

    object Apply(InvokeBinder binder, object[] args)
    {
        if (RenderContext.GetContext() is not null)
        {
            Current.Direct.TryInvoke(binder, args, out var direct);
            return direct;
        }

        var filled = Fill(args);
        var complete = Array.IndexOf(filled, empty) < 0;
        if (!complete || PaintList.Current is null)
            return new ShaderApplication(this, filled);

        var (floats, textures) = Values(filled);
        if (filled[0] is TextRun text)
            PaintList.Current.AddText(Current, text, floats, textures);
        else PaintList.Current.AddDraw(Current, (Polygon)filled[0], floats, textures);
        return null;
    }

    /// <summary>
    /// Get the shape, the floats and the textures of a call with all the remaining arguments.
    /// </summary>
    internal (ShaderDefinition Definition, object Shape, float[] Floats, object[] Textures) Resolve(object[] args)
    {
        var filled = Fill(args);
        if (Array.IndexOf(filled, empty) >= 0)
            throw new ArgumentException("buffer(...) needs every argument of the shader.");

        var (floats, textures) = Values(filled);
        return (Current, filled[0], floats, textures);
    }

    (float[] Floats, object[] Textures) Values(object[] filled)
    {
        var floats = new float[definition.FloatCount];
        var textures = new object[definition.TextureSlots.Length - definition.FloatCount];
        int floatIndex = 0, textureIndex = 0;
        for (int i = 0; i < definition.TextureSlots.Length; i++)
        {
            if (definition.TextureSlots[i])
                textures[textureIndex++] = filled[i + 1];
            else floats[floatIndex++] = (float)filled[i + 1];
        }

        return (floats, textures);
    }

    object[] Fill(object[] args)
    {
        var values = Split(args);
        var result = (object[])slots.Clone();
        int slot = 0;
        foreach (var (value, argument) in values)
        {
            while (slot < result.Length && result[slot] != empty)
                slot++;

            if (slot >= result.Length)
                throw new ArgumentException("The shader received more arguments than it has.");

            Validate(slot, value, argument, args[argument]);
            result[slot++] = value;
        }

        return result;
    }

    void Validate(int slot, object value, int argument, object received)
    {
        if (value == empty)
            return;

        var (expected, valid) = slot == 0
            ? ("Polygon", value is Polygon or TextRun)
            : definition.TextureSlots[slot - 1]
                ? ("texture", value is not float)
                : ("float", value is float);
        if (!valid)
            throw new ArgumentException(
                $"The shader expects {expected} at argument {argument + 1} and received {Name(received.GetType())}.");
    }

    static List<(object Value, int Argument)> Split(object[] args)
    {
        List<(object, int)> values = [];
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case Vec2 v: values.Add((v.X, i)); values.Add((v.Y, i)); break;
                case Vec3 v: values.Add((v.X, i)); values.Add((v.Y, i)); values.Add((v.Z, i)); break;
                case Vec4 v: values.Add((v.X, i)); values.Add((v.Y, i)); values.Add((v.Z, i)); values.Add((v.W, i)); break;
                case float v: values.Add((v, i)); break;
                case int v: values.Add(((float)v, i)); break;
                case double v: values.Add(((float)v, i)); break;
                case float[] many: foreach (var v in many) values.Add((v, i)); break;
                case string text: values.Add((Geometry.Text(text, Polygon.DefaultTextSize, null), i)); break;
                case null: throw new ArgumentNullException(nameof(args), "A shader received a null argument.");
                default: values.Add((args[i], i)); break;
            }
        }

        return values;
    }
}

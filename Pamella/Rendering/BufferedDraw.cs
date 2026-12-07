/* Author:  Leonardo Trevisan Silio
 * Date:    29/11/2026
 */
using System;
using System.Linq;
using System.Linq.Expressions;
using System.Collections.Generic;

using Blindness.Bind;
using Radiance.Shaders;
using Radiance.Bufferings;

namespace Pamella;

/// <summary>
/// Represents the values of a shader kept on the buffers. Used only inside Paint(() => buffer(...)).
/// </summary>
public sealed class BufferValues<TShader>
{
    BufferValues() { }
}

/// <summary>
/// Represents a call of a buffered shader. Used only inside Show(() => ...).
/// </summary>
public abstract class BufferedShaderCall
{
    private protected BufferedShaderCall() { }
}

/// <summary>
/// Represents the shader behind a BufferedShader, read again on each evaluation.
/// </summary>
sealed class BufferedSource(Func<object> shader)
{
    public object Shader() => shader();

    public BufferedShaderCall Call() => throw Outside();
    public BufferedShaderCall Call<T1>(T1 a1) => throw Outside();
    public BufferedShaderCall Call<T1, T2>(T1 a1, T2 a2) => throw Outside();
    public BufferedShaderCall Call<T1, T2, T3>(T1 a1, T2 a2, T3 a3) => throw Outside();
    public BufferedShaderCall Call<T1, T2, T3, T4>(T1 a1, T2 a2, T3 a3, T4 a4) => throw Outside();
    public BufferedShaderCall Call<T1, T2, T3, T4, T5>(T1 a1, T2 a2, T3 a3, T4 a4, T5 a5) => throw Outside();
    public BufferedShaderCall Call<T1, T2, T3, T4, T5, T6>(T1 a1, T2 a2, T3 a3, T4 a4, T5 a5, T6 a6) => throw Outside();
    public BufferedShaderCall Call<T1, T2, T3, T4, T5, T6, T7>(T1 a1, T2 a2, T3 a3, T4 a4, T5 a5, T6 a6, T7 a7) => throw Outside();

    static InvalidOperationException Outside()
        => new("A buffered shader can only be called inside Show(() => ...).");
}

/// <summary>
/// Represents a row of a batch store written by a view.
/// </summary>
readonly record struct BufferRow(BatchStore Store, int Row, float Depth, BufferedDraw Draw);

/// <summary>
/// Represents a part of the frame updated without Paint or composition.
/// </summary>
interface IBufferUpdate
{
    ViewNode View { get; }

    void Update();
}

/// <summary>
/// Represents a value read from boxes, evaluated again only when one of them changes.
/// </summary>
sealed class BufferExpression : IDisposable
{
    readonly Func<object> function;
    readonly Action changed;
    HashSet<INotifyBox> reads = [];
    volatile bool dirty = true;

    public BufferExpression(Func<object> function, IBufferUpdate owner)
    {
        this.function = function;
        changed = () =>
        {
            dirty = true;
            Scene.QueueUpdate(owner);
        };
    }

    public object Value { get; private set; }

    /// <summary>
    /// Evaluate the value when one of its boxes changed. Get if it was evaluated.
    /// </summary>
    public bool Refresh()
    {
        if (!dirty)
            return false;

        dirty = false;
        HashSet<INotifyBox> current = [];
        Value = BoxTracker.Track(function, current);
        foreach (var read in reads)
            if (!current.Contains(read))
                read.Changed -= changed;
        foreach (var read in current)
            if (!reads.Contains(read))
                read.Changed += changed;
        reads = current;
        return true;
    }

    public void Dispose()
    {
        foreach (var read in reads)
            read.Changed -= changed;
        reads = [];
        dirty = true;
    }
}

/// <summary>
/// Represents a shader call whose values live on the buffers of the scene.
/// </summary>
sealed class BufferedDraw : IBufferUpdate, IDisposable
{
    readonly ViewNode view;
    readonly BufferExpression shader;
    readonly BufferExpression[] arguments;
    readonly BufferExpression condition;

    public BufferedDraw(ViewNode view, Func<object>[] functions, Func<bool> when)
    {
        this.view = view;
        shader = new(() => Touch(functions[0]()), this);
        arguments = functions[1..].Select(function => new BufferExpression(function, this)).ToArray();
        condition = when is null ? null : new(() => when(), this);
    }

    public ViewNode View => view;
    public ShaderDefinition Definition { get; private set; }

    /// <summary>
    /// Read the sub shaders of a shader while the expression is tracked. Errors come again on Evaluate.
    /// </summary>
    static object Touch(object value)
    {
        try { _ = Application(value)?.Current; }
        catch (InvalidOperationException) { }
        return value;
    }

    static ShaderApplication Application(object value)
        => (value is Delegate function ? function.Target : value) switch
        {
            ShaderApplication application => application,
            PropertyShader property => property.Current(),
            _ => null
        };
    public object Shape { get; private set; }
    public float[] Floats { get; private set; }
    public object[] Textures { get; private set; }
    public bool Shown { get; private set; } = true;
    public int ComposedAt { get; set; } = -1;
    public List<BufferRow> Rows { get; } = [];

    /// <summary>
    /// Evaluate the values that changed. Called while the view paints.
    /// </summary>
    public void Prepare() => Evaluate();

    public void Update()
    {
        if (!view.Mounted || Definition is null)
            return;

        var floats = Floats;
        var shown = Shown;
        if (Evaluate())
        {
            Scene.MarkComposition();
            return;
        }

        if (!Scene.Composed(ComposedAt))
            return;

        foreach (var row in Rows)
        {
            for (int i = 0; i < floats.Length; i++)
                if (floats[i] != Floats[i])
                    row.Store.Write(row.Row, i, Floats[i]);

            if (shown != Shown)
                row.Store.Show(row, Shown && !view.Concealed);
        }
    }

    /// <summary>
    /// Evaluate the values that changed. Get if the shader, the shape or a texture changed.
    /// </summary>
    bool Evaluate()
    {
        if (condition is not null && condition.Refresh())
            Shown = (bool)condition.Value;

        var changed = shader.Refresh();
        foreach (var argument in arguments)
            changed |= argument.Refresh();
        if (!changed && Definition is not null)
            return false;

        var application = Application(shader.Value)
            ?? throw new InvalidOperationException(shader.Value is null
                ? "A buffered draw received a null shader."
                : "A buffered draw needs a shader created by shader(...).");
        ShaderDefinition definition;
        object shape;
        float[] floats;
        object[] textures;
        try
        {
            (definition, shape, floats, textures) = application.Resolve(
                arguments.Select(argument => argument.Value).ToArray());
        }
        catch (InvalidOperationException ex)
        {
            Scene.Report(view.GetType().Name, ex);
            Definition = null;
            return false;
        }
        if (shape is Polygon polygon)
            (definition, shape, floats) = definition.Over(polygon, floats);
        else definition = definition.Shifted;

        var reshaped = definition != Definition
            || !ReferenceEquals(shape, Shape)
            || !textures.SequenceEqual(Textures ?? []);
        Definition = definition;
        Floats = floats;
        Textures = textures;
        Shape = shape;
        return reshaped;
    }

    public void Dispose()
    {
        shader.Dispose();
        foreach (var argument in arguments)
            argument.Dispose();
        condition?.Dispose();
    }
}

/// <summary>
/// Represents the condition that shows or hides a child painted by a view.
/// </summary>
sealed class ChildCondition : IBufferUpdate, IDisposable
{
    readonly ViewNode parent;
    readonly ViewNode child;
    readonly BufferExpression condition;

    public ChildCondition(ViewNode parent, ViewNode child, Func<bool> when)
    {
        this.parent = parent;
        this.child = child;
        condition = new(() => when(), this);
    }

    public ViewNode View => parent;

    /// <summary>
    /// Evaluate the condition when it changed. Called while the view paints.
    /// </summary>
    public void Prepare()
    {
        if (condition.Refresh())
            child.Shown = (bool)condition.Value;
    }

    public void Update()
    {
        if (!parent.Mounted)
            return;

        var shown = child.Shown;
        Prepare();
        if (shown != child.Shown)
            Scene.Conceal(child);
    }

    public void Dispose() => condition.Dispose();
}

/// <summary>
/// Compiles the arguments of buffer(...) once for each call site.
/// </summary>
static class BufferCompiler
{
    sealed class Parameterizer : ExpressionVisitor
    {
        public ParameterExpression Values { get; } = Expression.Parameter(typeof(object[]), "values");
        public List<object> Constants { get; } = [];
        public List<Type> Types { get; } = [];

        protected override Expression VisitConstant(ConstantExpression node)
        {
            if (node.Value is null or string || node.Type.IsPrimitive || node.Type.IsEnum)
                return node;

            var index = Constants.Count;
            Constants.Add(node.Value);
            Types.Add(node.Type);
            return Expression.Convert(Expression.ArrayIndex(Values, Expression.Constant(index)), node.Type);
        }
    }

    static readonly Dictionary<string, List<(Type[] Types, Func<object[], object>[] Functions)>> cache = [];

    /// <summary>
    /// Get a function for each argument of the draw: the shader first, then its values.
    /// </summary>
    public static Func<object>[] Compile(LambdaExpression values)
    {
        if (values.Body is InvocationExpression invocation && IsBuffered(invocation.Expression.Type))
        {
            var buffered = Compile([ invocation.Expression, ..invocation.Arguments.Select(Unwrap) ]);
            var target = buffered[0];
            buffered[0] = () => Source(target()).Shader();
            return buffered;
        }

        if (values.Body is not MethodCallExpression call
            || call.Method.DeclaringType != typeof(Utils)
            || call.Method.Name != nameof(Utils.buffer))
            throw new ArgumentException("Show expects a buffered shader call, as () => face(Shape, Color).", nameof(values));

        return Compile(call.Arguments);
    }

    /// <summary>
    /// Get a function for each expression, compiled once for each call site.
    /// </summary>
    public static Func<object>[] Compile(IEnumerable<Expression> expressions)
    {
        var parameterizer = new Parameterizer();
        var bodies = expressions.Select(parameterizer.Visit).ToArray();
        var key = string.Join("\n", bodies.Select(body => body.ToString()));
        var types = parameterizer.Types.ToArray();

        Func<object[], object>[] functions;
        lock (cache)
        {
            if (!cache.TryGetValue(key, out var entries))
                cache[key] = entries = [];

            functions = entries.FirstOrDefault(entry => entry.Types.SequenceEqual(types)).Functions;
            if (functions is null)
            {
                functions = bodies
                    .Select(body => Expression.Lambda<Func<object[], object>>(
                        Expression.Convert(body, typeof(object)), parameterizer.Values).Compile())
                    .ToArray();
                entries.Add((types, functions));
            }
        }

        var constants = parameterizer.Constants.ToArray();
        return functions.Select(function => (Func<object>)(() => function(constants))).ToArray();
    }

    static bool IsBuffered(Type type)
        => type.Namespace == "Pamella" && type.Name.Split('`')[0] == nameof(BufferedShader);

    static BufferedSource Source(object value)
        => (value as Delegate)?.Target as BufferedSource
            ?? throw new InvalidOperationException(value is null
                ? "Show(() => ...) received a null buffered shader."
                : "Show(() => ...) needs a shader created by buffered(...).");

    static Expression Unwrap(Expression argument)
        => argument is UnaryExpression { NodeType: ExpressionType.Convert } convert
            && typeof(ShaderObject).IsAssignableFrom(convert.Type)
                ? convert.Operand
                : argument;

    public static void Clear()
    {
        lock (cache)
            cache.Clear();
    }
}

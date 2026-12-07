/* Author:  Leonardo Trevisan Silio
 * Date:    18/11/2026
 */
using System;
using System.Reflection;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

using Radiance;
using Radiance.Fonts;
using Radiance.Shaders;
using Radiance.Contexts;
using Radiance.Bufferings;
using static Radiance.Utils;

namespace Pamella;

/// <summary>
/// The functions used inside components.
/// </summary>
public static class Utils
{
    static PaintList Painting => PaintList.Current
        ?? throw new InvalidOperationException("This function can only be used inside Paint.");

    static ViewEvents Behaviour => ViewNode.Behaving?.Events
        ?? throw new InvalidOperationException("Events can only be registered inside Behaviour.");

    /// <summary>
    /// Create a shader. The position of the view is applied after its transformations.
    /// </summary>
    public static dynamic shader(Action function)
        => Create(function);

    /// <summary>
    /// Create a shader. The position of the view is applied after its transformations.
    /// </summary>
    public static dynamic shader<T1>(Action<T1> function)
        => Create(function);

    /// <summary>
    /// Create a shader. The position of the view is applied after its transformations.
    /// </summary>
    public static dynamic shader<T1, T2>(Action<T1, T2> function)
        => Create(function);

    /// <summary>
    /// Create a shader. The position of the view is applied after its transformations.
    /// </summary>
    public static dynamic shader<T1, T2, T3>(Action<T1, T2, T3> function)
        => Create(function);

    /// <summary>
    /// Create a shader. The position of the view is applied after its transformations.
    /// </summary>
    public static dynamic shader<T1, T2, T3, T4>(Action<T1, T2, T3, T4> function)
        => Create(function);

    /// <summary>
    /// Create a shader. The position of the view is applied after its transformations.
    /// </summary>
    public static dynamic shader<T1, T2, T3, T4, T5>(Action<T1, T2, T3, T4, T5> function)
        => Create(function);

    /// <summary>
    /// Create a shader. The position of the view is applied after its transformations.
    /// </summary>
    public static dynamic shader<T1, T2, T3, T4, T5, T6>(Action<T1, T2, T3, T4, T5, T6> function)
        => Create(function);

    /// <summary>
    /// Get the dynamic form of a typed shader, to fill only some of its arguments.
    /// </summary>
    public static dynamic shader(Delegate function, [CallerArgumentExpression(nameof(function))] string expression = null)
        => PropertyShader.From(expression, null)
            ?? function?.Target as DrawingResource
            ?? Create(function ?? throw new ArgumentNullException(nameof(function)));

    /// <summary>
    /// Get the shader of a property of the view, read on each call, or a default shader while the property is null.
    /// </summary>
    public static dynamic shader(Delegate property, Delegate fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        => Follow(property, fallback?.Target as ShaderApplication
            ?? throw new ArgumentException("The default needs a shader created by shader(...).", nameof(fallback)), expression);

    /// <summary>
    /// Get the shader of a property of the view, read on each call, or the default while the property is null.
    /// </summary>
    public static dynamic shader(Delegate property, Action fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        => Follow(property, Create(fallback), expression);

    /// <summary>
    /// Get the shader of a property of the view, read on each call, or the default while the property is null.
    /// </summary>
    public static dynamic shader<T1>(Delegate property, Action<T1> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        where T1 : ShaderObject
        => Follow(property, Create(fallback), expression);

    /// <summary>
    /// Get the shader of a property of the view, read on each call, or the default while the property is null.
    /// </summary>
    public static dynamic shader<T1, T2>(Delegate property, Action<T1, T2> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        where T1 : ShaderObject where T2 : ShaderObject
        => Follow(property, Create(fallback), expression);

    /// <summary>
    /// Get the shader of a property of the view, read on each call, or the default while the property is null.
    /// </summary>
    public static dynamic shader<T1, T2, T3>(Delegate property, Action<T1, T2, T3> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        where T1 : ShaderObject where T2 : ShaderObject where T3 : ShaderObject
        => Follow(property, Create(fallback), expression);

    /// <summary>
    /// Get the shader of a property of the view, read on each call, or the default while the property is null.
    /// </summary>
    public static dynamic shader<T1, T2, T3, T4>(Delegate property, Action<T1, T2, T3, T4> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        where T1 : ShaderObject where T2 : ShaderObject where T3 : ShaderObject where T4 : ShaderObject
        => Follow(property, Create(fallback), expression);

    static dynamic Follow(Delegate property, ShaderApplication fallback, string expression)
        => PropertyShader.From(expression, fallback)
            ?? (object)(property?.Target as DrawingResource)
            ?? fallback;

    static ShaderApplication Create(Delegate function)
    {
        Integration.Install();
        return SubShaderFamily.Holds(function)
            ? new ShaderApplication(SubShaderFamily.For(function), function)
            : new ShaderApplication(ShaderDefinition.For(function));
    }

    /// <summary>
    /// Get a shader kept on the buffers. Call it inside Show(() => ...).
    /// </summary>
    public static BufferedShader buffered(Shader shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader).Call;
    }

    /// <summary>
    /// Get a shader kept on the buffers. Call it inside Show(() => ...).
    /// </summary>
    public static BufferedShader<T1> buffered<T1>(Shader<T1> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader).Call<T1>;
    }

    /// <summary>
    /// Get a shader kept on the buffers. Call it inside Show(() => ...).
    /// </summary>
    public static BufferedShader<T1, T2> buffered<T1, T2>(Shader<T1, T2> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader).Call<T1, T2>;
    }

    /// <summary>
    /// Get a shader kept on the buffers. Call it inside Show(() => ...).
    /// </summary>
    public static BufferedShader<T1, T2, T3> buffered<T1, T2, T3>(Shader<T1, T2, T3> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader).Call<T1, T2, T3>;
    }

    /// <summary>
    /// Get a shader kept on the buffers. Call it inside Show(() => ...).
    /// </summary>
    public static BufferedShader<T1, T2, T3, T4> buffered<T1, T2, T3, T4>(Shader<T1, T2, T3, T4> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader).Call<T1, T2, T3, T4>;
    }

    /// <summary>
    /// Get a shader kept on the buffers. Call it inside Show(() => ...).
    /// </summary>
    public static BufferedShader<T1, T2, T3, T4, T5> buffered<T1, T2, T3, T4, T5>(Shader<T1, T2, T3, T4, T5> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader).Call<T1, T2, T3, T4, T5>;
    }

    /// <summary>
    /// Get a shader kept on the buffers. Call it inside Show(() => ...).
    /// </summary>
    public static BufferedShader<T1, T2, T3, T4, T5, T6> buffered<T1, T2, T3, T4, T5, T6>(Shader<T1, T2, T3, T4, T5, T6> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader).Call<T1, T2, T3, T4, T5, T6>;
    }

    /// <summary>
    /// Get a shader kept on the buffers. Call it inside Show(() => ...).
    /// </summary>
    public static BufferedShader<T1, T2, T3, T4, T5, T6, T7> buffered<T1, T2, T3, T4, T5, T6, T7>(Shader<T1, T2, T3, T4, T5, T6, T7> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader).Call<T1, T2, T3, T4, T5, T6, T7>;
    }

    /// <summary>
    /// Get a shader kept on the buffers that follows a function, as buffered(() => Face).
    /// </summary>
    [OverloadResolutionPriority(2)]
    public static BufferedShader buffered(Func<Shader> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader()).Call;
    }

    /// <summary>
    /// Get a shader kept on the buffers that follows a function, as buffered(() => Face).
    /// </summary>
    [OverloadResolutionPriority(2)]
    public static BufferedShader<T1> buffered<T1>(Func<Shader<T1>> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader()).Call<T1>;
    }

    /// <summary>
    /// Get a shader kept on the buffers that follows a function, as buffered(() => Face).
    /// </summary>
    [OverloadResolutionPriority(2)]
    public static BufferedShader<T1, T2> buffered<T1, T2>(Func<Shader<T1, T2>> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader()).Call<T1, T2>;
    }

    /// <summary>
    /// Get a shader kept on the buffers that follows a function, as buffered(() => Face).
    /// </summary>
    [OverloadResolutionPriority(2)]
    public static BufferedShader<T1, T2, T3> buffered<T1, T2, T3>(Func<Shader<T1, T2, T3>> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader()).Call<T1, T2, T3>;
    }

    /// <summary>
    /// Get a shader kept on the buffers that follows a function, as buffered(() => Face).
    /// </summary>
    [OverloadResolutionPriority(2)]
    public static BufferedShader<T1, T2, T3, T4> buffered<T1, T2, T3, T4>(Func<Shader<T1, T2, T3, T4>> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader()).Call<T1, T2, T3, T4>;
    }

    /// <summary>
    /// Get a shader kept on the buffers that follows a function, as buffered(() => Face).
    /// </summary>
    [OverloadResolutionPriority(2)]
    public static BufferedShader<T1, T2, T3, T4, T5> buffered<T1, T2, T3, T4, T5>(Func<Shader<T1, T2, T3, T4, T5>> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader()).Call<T1, T2, T3, T4, T5>;
    }

    /// <summary>
    /// Get a shader kept on the buffers that follows a function, as buffered(() => Face).
    /// </summary>
    [OverloadResolutionPriority(2)]
    public static BufferedShader<T1, T2, T3, T4, T5, T6> buffered<T1, T2, T3, T4, T5, T6>(Func<Shader<T1, T2, T3, T4, T5, T6>> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader()).Call<T1, T2, T3, T4, T5, T6>;
    }

    /// <summary>
    /// Get a shader kept on the buffers that follows a function, as buffered(() => Face).
    /// </summary>
    [OverloadResolutionPriority(2)]
    public static BufferedShader<T1, T2, T3, T4, T5, T6, T7> buffered<T1, T2, T3, T4, T5, T6, T7>(Func<Shader<T1, T2, T3, T4, T5, T6, T7>> shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        return new BufferedSource(() => shader()).Call<T1, T2, T3, T4, T5, T6, T7>;
    }

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or a default shader while it is null.
    /// </summary>
    public static BufferedShader buffered(Shader property, Shader fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        => Source(property, Application(fallback), expression).Call;

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or a default shader while it is null.
    /// </summary>
    public static BufferedShader<T1> buffered<T1>(Shader<T1> property, Shader<T1> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        => Source(property, Application(fallback), expression).Call<T1>;

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or a default shader while it is null.
    /// </summary>
    public static BufferedShader<T1, T2> buffered<T1, T2>(Shader<T1, T2> property, Shader<T1, T2> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        => Source(property, Application(fallback), expression).Call<T1, T2>;

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or a default shader while it is null.
    /// </summary>
    public static BufferedShader<T1, T2, T3> buffered<T1, T2, T3>(Shader<T1, T2, T3> property, Shader<T1, T2, T3> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        => Source(property, Application(fallback), expression).Call<T1, T2, T3>;

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or a default shader while it is null.
    /// </summary>
    public static BufferedShader<T1, T2, T3, T4> buffered<T1, T2, T3, T4>(Shader<T1, T2, T3, T4> property, Shader<T1, T2, T3, T4> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        => Source(property, Application(fallback), expression).Call<T1, T2, T3, T4>;

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or a default shader while it is null.
    /// </summary>
    public static BufferedShader<T1, T2, T3, T4, T5> buffered<T1, T2, T3, T4, T5>(Shader<T1, T2, T3, T4, T5> property, Shader<T1, T2, T3, T4, T5> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        => Source(property, Application(fallback), expression).Call<T1, T2, T3, T4, T5>;

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or a default shader while it is null.
    /// </summary>
    public static BufferedShader<T1, T2, T3, T4, T5, T6> buffered<T1, T2, T3, T4, T5, T6>(Shader<T1, T2, T3, T4, T5, T6> property, Shader<T1, T2, T3, T4, T5, T6> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        => Source(property, Application(fallback), expression).Call<T1, T2, T3, T4, T5, T6>;

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or a default shader while it is null.
    /// </summary>
    public static BufferedShader<T1, T2, T3, T4, T5, T6, T7> buffered<T1, T2, T3, T4, T5, T6, T7>(Shader<T1, T2, T3, T4, T5, T6, T7> property, Shader<T1, T2, T3, T4, T5, T6, T7> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        => Source(property, Application(fallback), expression).Call<T1, T2, T3, T4, T5, T6, T7>;

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or the default while it is null.
    /// </summary>
    public static BufferedShader<Polygon> buffered(Shader<Polygon> property, Action fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        => Source(property, Create(fallback), expression).Call<Polygon>;

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or the default while it is null.
    /// </summary>
    public static BufferedShader<Polygon, T1> buffered<T1, S1>(Shader<Polygon, T1> property, Action<S1> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        where S1 : ShaderObject
        => Source(property, Create(fallback), expression).Call<Polygon, T1>;

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or the default while it is null.
    /// </summary>
    public static BufferedShader<Polygon, T1, T2> buffered<T1, T2, S1, S2>(Shader<Polygon, T1, T2> property, Action<S1, S2> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        where S1 : ShaderObject
        where S2 : ShaderObject
        => Source(property, Create(fallback), expression).Call<Polygon, T1, T2>;

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or the default while it is null.
    /// </summary>
    public static BufferedShader<Polygon, T1, T2, T3> buffered<T1, T2, T3, S1, S2, S3>(Shader<Polygon, T1, T2, T3> property, Action<S1, S2, S3> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        where S1 : ShaderObject
        where S2 : ShaderObject
        where S3 : ShaderObject
        => Source(property, Create(fallback), expression).Call<Polygon, T1, T2, T3>;

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or the default while it is null.
    /// </summary>
    public static BufferedShader<Polygon, T1, T2, T3, T4> buffered<T1, T2, T3, T4, S1, S2, S3, S4>(Shader<Polygon, T1, T2, T3, T4> property, Action<S1, S2, S3, S4> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        where S1 : ShaderObject
        where S2 : ShaderObject
        where S3 : ShaderObject
        where S4 : ShaderObject
        => Source(property, Create(fallback), expression).Call<Polygon, T1, T2, T3, T4>;

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or the default while it is null.
    /// </summary>
    public static BufferedShader<Polygon, T1, T2, T3, T4, T5> buffered<T1, T2, T3, T4, T5, S1, S2, S3, S4, S5>(Shader<Polygon, T1, T2, T3, T4, T5> property, Action<S1, S2, S3, S4, S5> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        where S1 : ShaderObject
        where S2 : ShaderObject
        where S3 : ShaderObject
        where S4 : ShaderObject
        where S5 : ShaderObject
        => Source(property, Create(fallback), expression).Call<Polygon, T1, T2, T3, T4, T5>;

    /// <summary>
    /// Get a shader kept on the buffers that follows a property of the view, or the default while it is null.
    /// </summary>
    public static BufferedShader<Polygon, T1, T2, T3, T4, T5, T6> buffered<T1, T2, T3, T4, T5, T6, S1, S2, S3, S4, S5, S6>(Shader<Polygon, T1, T2, T3, T4, T5, T6> property, Action<S1, S2, S3, S4, S5, S6> fallback, [CallerArgumentExpression(nameof(property))] string expression = null)
        where S1 : ShaderObject
        where S2 : ShaderObject
        where S3 : ShaderObject
        where S4 : ShaderObject
        where S5 : ShaderObject
        where S6 : ShaderObject
        => Source(property, Create(fallback), expression).Call<Polygon, T1, T2, T3, T4, T5, T6>;

    static ShaderApplication Application(Delegate shader)
        => shader?.Target as ShaderApplication
            ?? throw new ArgumentException("The default needs a shader created by shader(...).", nameof(shader));

    static BufferedSource Source(Delegate property, ShaderApplication fallback, string expression)
    {
        object source = PropertyShader.From(expression, fallback);
        if (source is null && property?.Target is DrawingResource resource)
            source = resource;
        source ??= fallback;
        return new BufferedSource(() => source);
    }

    /// <summary>
    /// Create a shader kept on the buffers. Its polygon comes before the parameters of the function.
    /// </summary>
    [OverloadResolutionPriority(1)]
    public static BufferedShader<Polygon> buffered(Action function)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        var application = Create(function);
        return new BufferedSource(() => application).Call<Polygon>;
    }

    /// <summary>
    /// Create a shader kept on the buffers. Its polygon comes before the parameters of the function.
    /// </summary>
    [OverloadResolutionPriority(1)]
    public static BufferedShader<Polygon, T1> buffered<T1>(Action<T1> function)
        where T1 : ShaderObject
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        var application = Create(function);
        return new BufferedSource(() => application).Call<Polygon, T1>;
    }

    /// <summary>
    /// Create a shader kept on the buffers. Its polygon comes before the parameters of the function.
    /// </summary>
    [OverloadResolutionPriority(1)]
    public static BufferedShader<Polygon, T1, T2> buffered<T1, T2>(Action<T1, T2> function)
        where T1 : ShaderObject
        where T2 : ShaderObject
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        var application = Create(function);
        return new BufferedSource(() => application).Call<Polygon, T1, T2>;
    }

    /// <summary>
    /// Create a shader kept on the buffers. Its polygon comes before the parameters of the function.
    /// </summary>
    [OverloadResolutionPriority(1)]
    public static BufferedShader<Polygon, T1, T2, T3> buffered<T1, T2, T3>(Action<T1, T2, T3> function)
        where T1 : ShaderObject
        where T2 : ShaderObject
        where T3 : ShaderObject
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        var application = Create(function);
        return new BufferedSource(() => application).Call<Polygon, T1, T2, T3>;
    }

    /// <summary>
    /// Create a shader kept on the buffers. Its polygon comes before the parameters of the function.
    /// </summary>
    [OverloadResolutionPriority(1)]
    public static BufferedShader<Polygon, T1, T2, T3, T4> buffered<T1, T2, T3, T4>(Action<T1, T2, T3, T4> function)
        where T1 : ShaderObject
        where T2 : ShaderObject
        where T3 : ShaderObject
        where T4 : ShaderObject
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        var application = Create(function);
        return new BufferedSource(() => application).Call<Polygon, T1, T2, T3, T4>;
    }

    /// <summary>
    /// Create a shader kept on the buffers. Its polygon comes before the parameters of the function.
    /// </summary>
    [OverloadResolutionPriority(1)]
    public static BufferedShader<Polygon, T1, T2, T3, T4, T5> buffered<T1, T2, T3, T4, T5>(Action<T1, T2, T3, T4, T5> function)
        where T1 : ShaderObject
        where T2 : ShaderObject
        where T3 : ShaderObject
        where T4 : ShaderObject
        where T5 : ShaderObject
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        var application = Create(function);
        return new BufferedSource(() => application).Call<Polygon, T1, T2, T3, T4, T5>;
    }

    /// <summary>
    /// Create a shader kept on the buffers. Its polygon comes before the parameters of the function.
    /// </summary>
    [OverloadResolutionPriority(1)]
    public static BufferedShader<Polygon, T1, T2, T3, T4, T5, T6> buffered<T1, T2, T3, T4, T5, T6>(Action<T1, T2, T3, T4, T5, T6> function)
        where T1 : ShaderObject
        where T2 : ShaderObject
        where T3 : ShaderObject
        where T4 : ShaderObject
        where T5 : ShaderObject
        where T6 : ShaderObject
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        var application = Create(function);
        return new BufferedSource(() => application).Call<Polygon, T1, T2, T3, T4, T5, T6>;
    }

    /// <summary>
    /// Get the values of a shader kept on the buffers. Used only inside Paint(() => buffer(...)).
    /// </summary>
    [Obsolete("Use buffered(shader) and Show(() => face(...)).")]
    public static BufferValues<Shader<T1>> buffer<T1>(Shader<T1> shader, T1 a1)
        => throw OutsidePaint();

    /// <summary>
    /// Get the values of a shader kept on the buffers. Used only inside Paint(() => buffer(...)).
    /// </summary>
    [Obsolete("Use buffered(shader) and Show(() => face(...)).")]
    public static BufferValues<Shader<T1, T2>> buffer<T1, T2>(Shader<T1, T2> shader, T1 a1, T2 a2)
        => throw OutsidePaint();

    /// <summary>
    /// Get the values of a shader kept on the buffers. Used only inside Paint(() => buffer(...)).
    /// </summary>
    [Obsolete("Use buffered(shader) and Show(() => face(...)).")]
    public static BufferValues<Shader<T1, T2, T3>> buffer<T1, T2, T3>(Shader<T1, T2, T3> shader, T1 a1, T2 a2, T3 a3)
        => throw OutsidePaint();

    /// <summary>
    /// Get the values of a shader kept on the buffers. Used only inside Paint(() => buffer(...)).
    /// </summary>
    [Obsolete("Use buffered(shader) and Show(() => face(...)).")]
    public static BufferValues<Shader<T1, T2, T3, T4>> buffer<T1, T2, T3, T4>(Shader<T1, T2, T3, T4> shader, T1 a1, T2 a2, T3 a3, T4 a4)
        => throw OutsidePaint();

    /// <summary>
    /// Get the values of a shader kept on the buffers. Used only inside Paint(() => buffer(...)).
    /// </summary>
    [Obsolete("Use buffered(shader) and Show(() => face(...)).")]
    public static BufferValues<Shader<T1, T2, T3, T4, T5>> buffer<T1, T2, T3, T4, T5>(Shader<T1, T2, T3, T4, T5> shader, T1 a1, T2 a2, T3 a3, T4 a4, T5 a5)
        => throw OutsidePaint();

    /// <summary>
    /// Get the values of a shader kept on the buffers. Used only inside Paint(() => buffer(...)).
    /// </summary>
    [Obsolete("Use buffered(shader) and Show(() => face(...)).")]
    public static BufferValues<Shader<T1, T2, T3, T4, T5, T6>> buffer<T1, T2, T3, T4, T5, T6>(Shader<T1, T2, T3, T4, T5, T6> shader, T1 a1, T2 a2, T3 a3, T4 a4, T5 a5, T6 a6)
        => throw OutsidePaint();

    /// <summary>
    /// Get the values of a shader kept on the buffers. Used only inside Paint(() => buffer(...)).
    /// </summary>
    [Obsolete("Use buffered(shader) and Show(() => face(...)).")]
    public static BufferValues<Shader<T1, T2, T3, T4, T5, T6, T7>> buffer<T1, T2, T3, T4, T5, T6, T7>(Shader<T1, T2, T3, T4, T5, T6, T7> shader, T1 a1, T2 a2, T3 a3, T4 a4, T5 a5, T6 a6, T7 a7)
        => throw OutsidePaint();

    static InvalidOperationException OutsidePaint()
        => new("buffer(...) can only be used inside Paint(() => buffer(...)).");

    /// <summary>
    /// Get a random value between 0 and 1.
    /// </summary>
    public static float random()
        => Random.Shared.NextSingle();

    /// <summary>
    /// Get a random value between a minimum and a maximum.
    /// </summary>
    public static float random(float min, float max)
        => min + Random.Shared.NextSingle() * (max - min);

    /// <summary>
    /// Create a shape that moves the points of a shared geometry on the GPU, before place().
    /// </summary>
    public static Shape<float> shape(Action<val> transform, Polygon geometry)
    {
        ArgumentNullException.ThrowIfNull(transform, nameof(transform));
        ArgumentNullException.ThrowIfNull(geometry, nameof(geometry));
        var definition = new ShapeDefinition(transform, geometry, 1);
        return (a1) => new ParametricPolygon(definition, [ a1 ]);
    }

    /// <summary>
    /// Create a shape that moves the points of a shared geometry on the GPU, before place().
    /// </summary>
    public static Shape<float, float> shape(Action<val, val> transform, Polygon geometry)
    {
        ArgumentNullException.ThrowIfNull(transform, nameof(transform));
        ArgumentNullException.ThrowIfNull(geometry, nameof(geometry));
        var definition = new ShapeDefinition(transform, geometry, 2);
        return (a1, a2) => new ParametricPolygon(definition, [ a1, a2 ]);
    }

    /// <summary>
    /// Create a shape that moves the points of a shared geometry on the GPU, before place().
    /// </summary>
    public static Shape<float, float, float> shape(Action<val, val, val> transform, Polygon geometry)
    {
        ArgumentNullException.ThrowIfNull(transform, nameof(transform));
        ArgumentNullException.ThrowIfNull(geometry, nameof(geometry));
        var definition = new ShapeDefinition(transform, geometry, 3);
        return (a1, a2, a3) => new ParametricPolygon(definition, [ a1, a2, a3 ]);
    }

    /// <summary>
    /// Create a shape that moves the points of a shared geometry on the GPU, before place().
    /// </summary>
    public static Shape<float, float, float, float> shape(Action<val, val, val, val> transform, Polygon geometry)
    {
        ArgumentNullException.ThrowIfNull(transform, nameof(transform));
        ArgumentNullException.ThrowIfNull(geometry, nameof(geometry));
        var definition = new ShapeDefinition(transform, geometry, 4);
        return (a1, a2, a3, a4) => new ParametricPolygon(definition, [ a1, a2, a3, a4 ]);
    }

    /// <summary>
    /// Get the width of the view. Shader Only.
    /// </summary>
    public static val vw => Scope().Size.x;

    /// <summary>
    /// Get the height of the view. Shader Only.
    /// </summary>
    public static val vh => Scope().Size.y;

    /// <summary>
    /// Get the horizontal position of the pixel relative to the center of the view. Shader Only.
    /// </summary>
    public static val rx => (x - ScreenDependence.PanX) / ScreenDependence.Zoom - Scope().Center.x;

    /// <summary>
    /// Get the vertical position of the pixel relative to the center of the view. Shader Only.
    /// </summary>
    public static val ry => (y - ScreenDependence.PanY) / ScreenDependence.Zoom - Scope().Center.y;

    /// <summary>
    /// Fit the points on the view: move to its center, scale from (-1, 1) to its size and apply the
    /// transformation of the screen. A text or a canvas draw is only moved. Shader Only.
    /// </summary>
    public static void place()
    {
        var scope = Scope();
        var p = pos;
        var local = scope.Shift is null
            ? vec(p.x * scope.Size.x / 2, p.y * scope.Size.y / 2)
            : vec(p.x + scope.Shift.x, p.y + scope.Shift.y);
        var world = local + scope.Center;
        pos = vec(
            world.x * ScreenDependence.Zoom + ScreenDependence.PanX,
            world.y * ScreenDependence.Zoom + ScreenDependence.PanY,
            p.z);
        ShaderScope.Placed = true;
    }

    /// <summary>
    /// Scale the points from the center of the view, before or after place(). Shader Only.
    /// </summary>
    public static void scale(val width, val height)
    {
        var scope = Scope();
        var p = pos;
        if (!ShaderScope.Placed)
        {
            pos = vec(p.x * width, p.y * height, p.z);
            return;
        }

        var cx = scope.Center.x * ScreenDependence.Zoom + ScreenDependence.PanX;
        var cy = scope.Center.y * ScreenDependence.Zoom + ScreenDependence.PanY;
        pos = vec(cx + (p.x - cx) * width, cy + (p.y - cy) * height, p.z);
    }

    /// <summary>
    /// Scale the points from the center of the view, before or after place(). Shader Only.
    /// </summary>
    public static void scale(val factor)
        => scale(factor, factor);

    static (vec2 Center, vec2 Size, vec2 Shift) Scope()
    {
        if (RenderContext.GetContext() is null || ShaderScope.Size is null)
            throw new InvalidOperationException("This function can only be used inside a shader of a view.");
        return (ShaderScope.Center, ShaderScope.Size, ShaderScope.Shift);
    }

    /// <summary>
    /// Create a drawing function. A Graphics parameter is filled by the paint context.
    /// </summary>
    public static dynamic canvas(Delegate function)
        => function.Target as CanvasResource ?? new CanvasResource(function);

    /// <summary>
    /// Create a sub tree of views owned by the current view.
    /// </summary>
    public static dynamic view(Func<ViewContext, View> recipe)
        => new ViewResource(recipe, ViewNode.Owner);

    /// <summary>
    /// Bind a constructor argument to a expression.
    /// </summary>
    public static Bindable<T> bind<T>(Expression<Func<T>> source)
    {
        LocalBinds.Register(source);
        return new(source);
    }

    /// <summary>
    /// Share a property among the views of this type with the same key. Call it inside Design.
    /// </summary>
    public static void shared<T>(object key, Expression<Func<T>> property)
        => Share(property, () => key);

    /// <summary>
    /// Share a property among the views of this type with the same value of the key. Call it inside Design.
    /// </summary>
    public static void shared<TKey, T>(Func<TKey> key, Expression<Func<T>> property)
    {
        ArgumentNullException.ThrowIfNull(key, nameof(key));
        Share(property, () => key());
    }

    static void Share<T>(Expression<Func<T>> property, Func<object> key)
    {
        ArgumentNullException.ThrowIfNull(property, nameof(property));
        var view = ViewNode.Owner
            ?? throw new InvalidOperationException("shared(...) can only be used inside Design.");
        if (property.Body is not MemberExpression { Member: PropertyInfo info, Expression: var target }
            || target?.Type.IsAssignableFrom(view.GetType()) != true)
            throw new ArgumentException("shared(...) expects a property of the view, as () => Hover.", nameof(property));

        view.AddShared<T>(info.Name, key);
    }

    /// <summary>
    /// Make the current view the owner of a resource, released when the view is released.
    /// </summary>
    public static T Draw<T>(T resource)
    {
        if (resource is IDisposable disposable)
            ViewNode.Owner?.AddCleanup(disposable.Dispose);
        return resource;
    }

    /// <summary>
    /// Get a text to send to a shader, breaking lines wider than the maximum width. place() aligns it on the view.
    /// </summary>
    public static TextRun text(string value, float size = Polygon.DefaultTextSize, IFont font = null,
        float maxWidth = float.PositiveInfinity, Align horizontal = Align.Center, Align vertical = Align.Center)
        => Geometry.Text(value, size, font, maxWidth, horizontal, vertical);

    /// <summary>
    /// Restrict what is painted after this call by the current Paint.
    /// </summary>
    public static void Clip(float x, float y, float width, float height)
        => Painting.AddClip(new Area(x, y, width, height));

    /// <summary>
    /// Restrict what is painted after this call by the current Paint.
    /// </summary>
    public static void Clip(Area area)
        => Painting.AddClip(area);

    /// <summary>
    /// Move the children painted after this call.
    /// </summary>
    public static void Offset(float x, float y)
        => Painting.AddOffset(x, y);

    /// <summary>
    /// Get the area of a view or of a view resource.
    /// </summary>
    public static Area Measure(object target) => target switch
    {
        ViewResource resource => resource.Measure(),
        View view => ((ViewNode)(object)view).MeasureArea(),
        _ => throw new ArgumentException("Only views can be measured.", nameof(target))
    };

    /// <summary>
    /// Stop sending the current event to the parents.
    /// </summary>
    public static void StopPropagation()
        => InputRouter.StopPropagation();

    /// <summary>
    /// Give the keyboard focus to a view.
    /// </summary>
    public static void Focus(View view)
        => InputRouter.Focus((ViewNode)(object)view);

    public static event Action<Input, Modifier> OnKeyDown
    {
        add => Behaviour.KeyDown += value;
        remove => Behaviour.KeyDown -= value;
    }

    public static event Action<Input, Modifier> OnKeyUp
    {
        add => Behaviour.KeyUp += value;
        remove => Behaviour.KeyUp -= value;
    }

    public static event Action<(float x, float y)> OnMouseMove
    {
        add => Behaviour.MouseMove += value;
        remove => Behaviour.MouseMove -= value;
    }

    public static event Action<MouseButton> OnMouseDown
    {
        add => Behaviour.MouseDown += value;
        remove => Behaviour.MouseDown -= value;
    }

    public static event Action<MouseButton> OnMouseUp
    {
        add => Behaviour.MouseUp += value;
        remove => Behaviour.MouseUp -= value;
    }

    public static event Action<float> OnMouseWheel
    {
        add => Behaviour.MouseWheel += value;
        remove => Behaviour.MouseWheel -= value;
    }

    public static event Action OnMouseEnter
    {
        add => Behaviour.MouseEnter += value;
        remove => Behaviour.MouseEnter -= value;
    }

    public static event Action OnMouseLeave
    {
        add => Behaviour.MouseLeave += value;
        remove => Behaviour.MouseLeave -= value;
    }

    public static event Action<float, float> OnResize
    {
        add => Behaviour.Resize += value;
        remove => Behaviour.Resize -= value;
    }

    public static event Action<string> OnTextInput
    {
        add => Behaviour.TextInput += value;
        remove => Behaviour.TextInput -= value;
    }

    public static event Action<bool> OnFocusChange
    {
        add => Behaviour.FocusChange += value;
        remove => Behaviour.FocusChange -= value;
    }

    public static event Action<string[]> OnFileDrop
    {
        add => Behaviour.FileDrop += value;
        remove => Behaviour.FileDrop -= value;
    }
}

/* Author:  Leonardo Trevisan Silio
 * Date:    18/11/2026
 */
using System;
using System.Linq;
using System.Reflection;
using System.Linq.Expressions;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Runtime.CompilerServices;

using Blindness.Bind;
using Blindness.Bind.Boxes;
using Blindness.Core;
using Blindness.Core.Injections;
using Blindness.Injection;

namespace Pamella;

/// <summary>
/// Stores the services available to the Deps functions.
/// </summary>
public sealed class AppServices
{
    readonly Dictionary<Type, Func<object>> services = [];

    /// <summary>
    /// Add a service created once, when first used.
    /// </summary>
    public AppServices Add<T>() where T : class, new()
    {
        var instance = new Lazy<T>(() => new T());
        services[typeof(T)] = () => instance.Value;
        return this;
    }

    /// <summary>
    /// Add a service instance.
    /// </summary>
    public AppServices Add<T>(T instance) where T : class
    {
        services[typeof(T)] = () => instance;
        return this;
    }

    internal bool TryGet(Type type, out object service)
    {
        var found = services.TryGetValue(type, out var factory);
        service = found ? factory() : null;
        return found;
    }
}

/// <summary>
/// Create nodes using the services of the application.
/// </summary>
sealed class ViewDepFunction : DepFunction
{
    public override object Call(Type type, DependencySystem depSys, InjectionArgs args)
    {
        var constructor = type.GetConstructor(Type.EmptyTypes)
            ?? throw new MissingMethodException($"The type {type} needs a empty constructor.");

        try
        {
            var obj = constructor.Invoke([]);
            var deps = type.GetMethod("Deps");
            if (deps is not null)
            {
                var values = deps.GetParameters()
                    .Select(parameter => ViewFactory.Services.TryGet(parameter.ParameterType, out var service)
                        ? service
                        : depSys.Get(parameter.ParameterType, args))
                    .ToArray();
                deps.Invoke(obj, values);
            }

            if (obj is Node node)
                node.Load();

            return obj;
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }
}

/// <summary>
/// Create and configure views. Used by the generated constructor functions.
/// </summary>
public static class ViewFactory
{
    static readonly ViewDepFunction function = new();
    static readonly ConcreteFilter filter = new();

    /// <summary>
    /// Get the services available to the Deps functions.
    /// </summary>
    public static AppServices Services { get; internal set; } = new();

    /// <summary>
    /// Create a view from its interface.
    /// </summary>
    public static T Create<T>() where T : View
        => (T)(object)Create(typeof(T));

    internal static ViewNode Create(Type type)
    {
        Integration.Install();
        type = DependencySystem.Shared.GetCompatibilityType(type) ?? type;
        return (ViewNode)DependencySystem.Shared.Get(type, function, [ filter ]);
    }

    /// <summary>
    /// Register a property defined by a constructor argument.
    /// </summary>
    public static void MarkArgument(View view, string property)
        => ((ViewNode)(object)view).MarkArgument(property);

    /// <summary>
    /// Make a view the parent of another.
    /// </summary>
    public static void Adopt(View parent, View child)
        => ((ViewNode)(object)parent).AddChild((ViewNode)(object)child);

    /// <summary>
    /// Make a view the parent of many others.
    /// </summary>
    public static void Adopt(View parent, IEnumerable<View> children)
    {
        foreach (var child in children)
            Adopt(parent, child);
    }

    /// <summary>
    /// Bind a property of a view to a expression.
    /// </summary>
    public static void Bind<T>(View view, Type owner, string property, Expression<Func<T>> source)
    {
        LocalBinds.Consume(source);
        var info = owner.GetProperty(property);
        var body = source.Body.RemoveTypeCast();
        if (body is MemberExpression { Member: PropertyInfo member } && ViewPropertyLink.IsViewProperty(member))
        {
            var left = Expression.Property(Expression.Constant(view, owner), info);
            var same = typeof(ViewFactory)
                .GetMethod(nameof(Same), BindingFlags.NonPublic | BindingFlags.Static)
                .MakeGenericMethod(typeof(T));
            view.Bind(Expression.Lambda<Func<bool>>(Expression.Equal(left, source.Body, false, same)));
            return;
        }

        var computed = new ComputedBox<T>(source.Compile());
        var box = Binding.Get(view).Dictionary.GetBox(property, typeof(T));
        Box.SetInner(box, computed);
        ((ViewNode)(object)view).AddCleanup(computed.Dispose);
    }

    internal static void BindComputed<T>(View view, string property, Type type, Func<T> function)
    {
        var create = typeof(ViewFactory)
            .GetMethod(nameof(CreateComputed), BindingFlags.NonPublic | BindingFlags.Static)
            .MakeGenericMethod(type);
        var computed = (IDisposable)create.Invoke(null, [(Func<object>)(() => function())]);
        var box = Binding.Get(view).Dictionary.GetBox(property, type);
        Box.SetInner(box, computed);
        ((ViewNode)(object)view).AddCleanup(computed.Dispose);
    }

    static IDisposable CreateComputed<T>(Func<object> function)
        => new ComputedBox<T>(() => (T)function());

    /// <summary>
    /// Remove the binding a property got inside Design, so an argument replaces it.
    /// </summary>
    public static void Release(View view, string property)
    {
        if (!((ViewNode)(object)view).IsLocal(property))
            return;

        var type = view.GetType().GetProperty(property).PropertyType;
        typeof(ViewFactory)
            .GetMethod(nameof(ReleaseBox), BindingFlags.NonPublic | BindingFlags.Static)
            .MakeGenericMethod(type)
            .Invoke(null, [ view, property ]);
    }

    static void ReleaseBox<T>(View view, string property)
    {
        var box = Binding.Get(view).Dictionary.GetBox(property, typeof(T));
        (Box.GetInner(box) as IDisposable)?.Dispose();
        Box.SetInner(box, new ValueBox<T>(default(T)));
    }

    /// <summary>
    /// Get if a property got a binding inside Design, which a default value must not replace.
    /// </summary>
    public static bool IsLocal(View view, string property)
        => ((ViewNode)(object)view).IsLocal(property);

    static bool Same<T>(T left, T right)
        => EqualityComparer<T>.Default.Equals(left, right);
}

/// <summary>
/// Stores the generated views and loads their shared resources.
/// </summary>
public static class ViewRegistry
{
    sealed class Entry(Type view, Type concrete)
    {
        public Type View => view;
        public Type Concrete => concrete;
    }

    static readonly Dictionary<string, Entry> byName = [];
    static readonly Dictionary<Type, Entry> byConcrete = [];
    static readonly HashSet<Assembly> libraries = [];

    /// <summary>
    /// Register a generated view.
    /// </summary>
    public static void Register(Type view, Type concrete)
    {
        var entry = new Entry(view, concrete);
        byName[view.FullName] = entry;
        byConcrete[concrete] = entry;
    }

    /// <summary>
    /// Register a referenced assembly with generated views.
    /// </summary>
    public static void RegisterLibrary(Assembly assembly)
    {
        if (assembly == Assembly.GetEntryAssembly() || !libraries.Add(assembly))
            return;

        DependencySystem.Shared.AddAssembly(assembly);
        RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
    }

    internal static Type FindView(string fullName)
        => byName.TryGetValue(fullName, out var entry) ? entry.View : null;

    internal static Type FindByConcrete(Type concrete)
        => byConcrete.TryGetValue(concrete, out var entry) ? entry.View : null;

    internal static Type FindByConcreteName(string fullName)
        => byName.Values.FirstOrDefault(entry => entry.Concrete.FullName == fullName)?.View;
}

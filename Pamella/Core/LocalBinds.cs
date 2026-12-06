/* Author:  Leonardo Trevisan Silio
 * Date:    30/11/2026
 */
using System;
using System.Reflection;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

using Blindness.Bind;
using Blindness.Bind.Boxes;

namespace Pamella;

/// <summary>
/// Turns the binds created inside Design and not sent to a view into bindings of the view itself.
/// </summary>
static class LocalBinds
{
    sealed class State
    {
        public bool Consumed;
        public bool Local;
    }

    sealed class Computation : ExpressionVisitor
    {
        public bool Found { get; private set; }

        public override Expression Visit(Expression node)
        {
            if (node is null || Found)
                return node;

            Found = !Reversible(node);
            return Found ? node : base.Visit(node);
        }

        static bool Reversible(Expression node) => node switch
        {
            BinaryExpression { NodeType: ExpressionType.Add or ExpressionType.Subtract
                or ExpressionType.Multiply or ExpressionType.Divide } binary
                => binary.Method is null
                    && binary.Left.Type == binary.Right.Type
                    && binary.Type == binary.Left.Type,
            UnaryExpression { NodeType: ExpressionType.Negate or ExpressionType.Not } unary
                => unary.Method is null,
            _ => node.NodeType is ExpressionType.MemberAccess or ExpressionType.Constant
                or ExpressionType.Convert or ExpressionType.Parameter
        };
    }

    static readonly ConditionalWeakTable<LambdaExpression, State> states = [];
    static readonly MethodInfo computed = typeof(LocalBinds)
        .GetMethod(nameof(Computed), BindingFlags.NonPublic | BindingFlags.Static);

    /// <summary>
    /// Store a bind created while a view runs its Design.
    /// </summary>
    public static void Register(LambdaExpression source)
    {
        if (ViewNode.Owner is not { Designing: true } owner)
            return;

        states.AddOrUpdate(source, new State());
        owner.AddDesignBind(source);
    }

    /// <summary>
    /// Mark a bind as an argument of a view.
    /// </summary>
    public static void Consume(LambdaExpression source)
    {
        if (source is null || !states.TryGetValue(source, out var state))
            return;

        if (state.Local)
            throw new InvalidOperationException(
                "This bind was applied inside Design as a binding of the view. Pass it to the view inside Design.");

        state.Consumed = true;
    }

    /// <summary>
    /// Apply a bind of the form A == B that no view received.
    /// </summary>
    public static void Apply(ViewNode view, LambdaExpression source)
    {
        if (!states.TryGetValue(source, out var state) || state.Consumed)
            return;

        if (source.Body.RemoveTypeCast() is not BinaryExpression { NodeType: ExpressionType.Equal } equal)
            return;

        if (equal.Left.RemoveTypeCast() is not MemberExpression { Member: PropertyInfo property } left
            || !ViewPropertyLink.IsViewProperty(property))
            throw new ArgumentException(
                "A bind inside Design needs a property of a view on the left, as bind(() => Shape == RoundRect(Width, Height)).");

        state.Local = true;
        var target = left.Expression is ConstantExpression constant
            ? (ViewNode)constant.Value
            : (ViewNode)Expression.Lambda(left.Expression).Compile().DynamicInvoke();

        var finder = new Computation();
        finder.Visit(equal.Right);
        if (!finder.Found)
        {
            ((View)(object)view).Bind((Expression<Func<bool>>)source);
            target.MarkLocal(property.Name);
            return;
        }

        var right = equal.Right.RemoveTypeCast();
        if (right.Type != property.PropertyType)
            right = Expression.Convert(right, property.PropertyType);

        var function = BufferCompiler.Compile([ right ])[0];
        computed.MakeGenericMethod(property.PropertyType).Invoke(null, [ target, property.Name, function ]);
    }

    static void Computed<T>(ViewNode target, string property, Func<object> function)
    {
        var box = Binding.Get(target).Dictionary.GetBox(property, typeof(T));
        var value = new ComputedBox<T>(() => (T)function(), placed => throw new InvalidOperationException(
            $"{property} is computed by a bind inside Design whose expression has no inverse, so it cannot receive values. Change the values the bind reads instead."));
        Box.SetInner(box, value);
        target.AddCleanup(value.Dispose);
        target.MarkLocal(property);
    }
}

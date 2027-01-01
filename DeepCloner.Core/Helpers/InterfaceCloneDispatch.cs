using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace DeepCloner.Core.Helpers;

/// <summary>
/// Central dispatch for honoring user-implemented <see cref="IDeepCloneable{T}"/> /
/// <see cref="IShallowCloneable{T}"/> implementations during cloning.
/// </summary>
/// <remarks>
/// A thread-static in-progress set guards against reentrancy: a manual
/// <c>DeepClone()</c> implementation that delegates back to
/// <c>DeepClonerExtensions.DeepClone(this)</c> would otherwise recurse forever
/// now that the root object is honored as well. When the same object (by
/// reference) re-enters while its interface implementation is already executing
/// on this thread, honoring is declined and the caller falls back to structural
/// cloning for that inner call, which is exactly the delegation pattern.
/// (For struct values the guard keys on the boxed copy, so it cannot reliably
/// detect reentry across separate boxes; struct implementations must not
/// delegate to the extension on themselves.)
/// </remarks>
internal static class InterfaceCloneDispatch
{
    private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
    {
        internal static readonly ReferenceEqualityComparer Instance = new();

        public bool Equals(object? x, object? y) => ReferenceEquals(x, y);

        public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
    }

    [ThreadStatic] private static HashSet<object>? _deepCloneInProgress;

    [ThreadStatic] private static HashSet<object>? _shallowCloneInProgress;

    private static readonly ConcurrentDictionary<Type, MethodInfo> _deepCloneMethods = new();

    private static readonly ConcurrentDictionary<Type, MethodInfo> _shallowCloneMethods = new();

    /// <summary>
    /// Calls <see cref="IDeepCloneable{T}.DeepClone"/> when <paramref name="value"/>
    /// implements <see cref="IDeepCloneable{T}"/> for its static type <typeparamref name="T"/>
    /// (and is not already being honored on this thread).
    /// </summary>
    public static bool TryDeepClone<T>(T? value, out T? result)
    {
        result = default;

        if (value is IDeepCloneable<T> deepCloneable && TryEnterDeepClone(value))
        {
            try
            {
                result = deepCloneable.DeepClone();
                return true;
            }
            finally
            {
                ExitDeepClone(value);
            }
        }

        return false;
    }

    /// <summary>
    /// Calls <see cref="IShallowCloneable{T}.ShallowClone"/> when <paramref name="value"/>
    /// implements <see cref="IShallowCloneable{T}"/> for its static type <typeparamref name="T"/>
    /// (and is not already being honored on this thread).
    /// </summary>
    public static bool TryShallowClone<T>(T? value, out T? result)
    {
        result = default;

        if (value is IShallowCloneable<T> shallowCloneable && TryEnterShallowClone(value))
        {
            try
            {
                result = shallowCloneable.ShallowClone();
                return true;
            }
            finally
            {
                ExitShallowClone(value);
            }
        }

        return false;
    }

    /// <summary>
    /// Reflection-based variant for call sites that only know the declared type as a
    /// runtime <see cref="Type"/> (root values seen as <see cref="object"/>, abstract
    /// array elements): honors the value when its runtime type implements
    /// <c>IDeepCloneable&lt;<paramref name="typeArgument"/></c>).
    /// </summary>
    public static bool TryDeepCloneForType(object? value, Type? typeArgument, out object? result)
    {
        result = null;

        if (value is null || !TryCreateCloneInterface(typeof(IDeepCloneable<>), typeArgument, value.GetType(), out _))
            return false;

        if (!TryEnterDeepClone(value))
            return false;

        try
        {
            result = GetDeepCloneMethod(typeArgument!).Invoke(value, null);
            return true;
        }
        finally
        {
            ExitDeepClone(value);
        }
    }

    /// <summary>Shallow counterpart of <see cref="TryDeepCloneForType"/>.</summary>
    public static bool TryShallowCloneForType(object? value, Type? typeArgument, out object? result)
    {
        result = null;

        if (value is null || !TryCreateCloneInterface(typeof(IShallowCloneable<>), typeArgument, value.GetType(), out _))
            return false;

        if (!TryEnterShallowClone(value))
            return false;

        try
        {
            result = GetShallowCloneMethod(typeArgument!).Invoke(value, null);
            return true;
        }
        finally
        {
            ExitShallowClone(value);
        }
    }

    private static bool TryCreateCloneInterface(Type openInterfaceType, Type? typeArgument, Type valueType, out Type? interfaceType)
    {
        interfaceType = null;

        if (typeArgument is null)
            return false;

        try
        {
            interfaceType = openInterfaceType.MakeGenericType(typeArgument);
        }
        catch (ArgumentException)
        {
            // Pointer/function-pointer (and some other) types cannot be generic
            // arguments; such values are simply never honored through the interface.
            return false;
        }

        return interfaceType.IsAssignableFrom(valueType);
    }

    /// <summary>
    /// Whether <paramref name="type"/> implements <c>IDeepCloneable&lt;itself&gt;</c>.
    /// Used at cloner-generation time to avoid skipping otherwise-safe fields whose
    /// custom implementation must still be honored.
    /// </summary>
    internal static bool ImplementsSelfDeepCloneable(Type? type)
    {
        if (type is null || type.IsPointer || type.IsByRef)
            return false;

        try
        {
            return typeof(IDeepCloneable<>).MakeGenericType(type).IsAssignableFrom(type);
        }
        catch (ArgumentException)
        {
            // Types that cannot be generic arguments (e.g. function pointers) never
            // implement the interface for themselves.
            return false;
        }
    }

    private static MethodInfo GetDeepCloneMethod(Type typeArgument)
        => _deepCloneMethods.GetOrAdd(
            typeArgument,
            static type => typeof(IDeepCloneable<>).MakeGenericType(type).GetMethod(nameof(IDeepCloneable<object>.DeepClone))!);

    private static MethodInfo GetShallowCloneMethod(Type typeArgument)
        => _shallowCloneMethods.GetOrAdd(
            typeArgument,
            static type => typeof(IShallowCloneable<>).MakeGenericType(type).GetMethod(nameof(IShallowCloneable<object>.ShallowClone))!);

    private static bool TryEnterDeepClone(object value)
        => (_deepCloneInProgress ??= new HashSet<object>(ReferenceEqualityComparer.Instance)).Add(value);

    private static void ExitDeepClone(object value) => _deepCloneInProgress?.Remove(value);

    private static bool TryEnterShallowClone(object value)
        => (_shallowCloneInProgress ??= new HashSet<object>(ReferenceEqualityComparer.Instance)).Add(value);

    private static void ExitShallowClone(object value) => _shallowCloneInProgress?.Remove(value);
}

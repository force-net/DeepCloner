namespace DeepCloner.Core.Helpers;

internal static class DeepClonerGenerator
{
    public static T? CloneObject<T>(T? obj)
    {
        // Honor a user implementation on the root object itself. The static-T check
        // also covers values seen as object/interfaces: IDeepCloneable<out T> is
        // covariant, so a self-implementing runtime type matches any static type it
        // is assignable to. Reentrant delegations to this method from within such
        // an implementation decline honoring and fall through to the structural
        // clone below.
        if (InterfaceCloneDispatch.TryDeepClone(obj, out var honored))
            return honored;

        if (obj is ValueType)
        {
            var type = obj.GetType();
            if (typeof(T) == type)
            {
                if (DeepClonerSafeTypes.CanReturnSameObject(type))
                    return obj;

                return CloneStructInternal(obj, new DeepCloneState());
            }
        }

        return (T?)CloneClassRoot(obj);
    }

    private static object? CloneClassRoot(object? obj)
    {
        if (obj == null)
            return null;

        var cloner = (Func<object, DeepCloneState, object>)DeepClonerCache.GetOrAddClass(obj.GetType(), t => GenerateCloner(t, true));

        // null -> should return same type
        if (cloner == null)
            return obj;

        return cloner(obj, new DeepCloneState());
    }

    internal static object? CloneClassInternal(object? obj, DeepCloneState state)
    {
        if (obj == null)
            return null;

        // loop first: an object whose clone is already known (structural or honored)
        // must be returned without invoking anything again.
        var knownRef = state.GetKnownRef(obj);
        if (knownRef != null)
            return knownRef;

        // Honor IDeepCloneable<runtime type> implementations for nested values whose
        // declared field type is not known at this call site (abstract array
        // elements, clone-to internals). The declared-type check lives in
        // CloneClassFieldInternal below.
        if (InterfaceCloneDispatch.TryDeepCloneForType(obj, obj.GetType(), out var honored))
        {
            if (honored != null)
                state.AddKnownRef(obj, honored);

            return honored;
        }

        var cloner = (Func<object, DeepCloneState, object>)DeepClonerCache.GetOrAddClass(obj.GetType(), t => GenerateCloner(t, true));

        // safe object
        if (cloner == null)
            return obj;

        return cloner(obj, state);
    }

    /// <summary>
    /// Clones a nested class-typed field/element, honoring
    /// <c>IDeepCloneable&lt;TField&gt;</c> when the value implements it for the
    /// declared field type; otherwise falls back to <see cref="CloneClassInternal"/>
    /// (which itself honors <c>IDeepCloneable&lt;runtime type&gt;</c>). The honored
    /// result is registered in <paramref name="state"/> so shared/cyclic references
    /// through honored objects are preserved within this root operation.
    /// </summary>
    internal static TField? CloneClassFieldInternal<TField>(TField? obj, DeepCloneState state)
    {
        if (obj is null)
            return default;

        var knownRef = state.GetKnownRef(obj);
        if (knownRef != null)
            return (TField)knownRef;

        if (InterfaceCloneDispatch.TryDeepClone(obj, out var honored))
        {
            if (honored != null)
                state.AddKnownRef(obj, honored);

            return honored;
        }

        return (TField?)CloneClassInternal(obj, state);
    }

    internal static T CloneStructInternal<T>(T obj, DeepCloneState state) // where T : struct
    {
        // Honor IDeepCloneable<T> struct implementations before the safe-type
        // shortcut below: a custom implementation wins even for otherwise-safe structs.
        if (InterfaceCloneDispatch.TryDeepClone(obj, out var honored))
            return honored;

        // no loops, no nulls, no inheritance
        var cloner = GetClonerForValueType<T>();

        // safe ojbect
        if (cloner == null)
            return obj;

        return cloner(obj, state);
    }

    // when we can't use code generation, we can use these methods
    internal static T[] Clone1DimArraySafeInternal<T>(T[] obj, DeepCloneState state)
    {
        var l = obj.Length;
        var outArray = new T[l];
        state.AddKnownRef(obj, outArray);
        Array.Copy(obj, outArray, obj.Length);
        return outArray;
    }

    internal static T[]? Clone1DimArrayStructInternal<T>(T[]? obj, DeepCloneState state)
    {
        // not null from called method, but will check it anyway
        if (obj == null) return null;
        var l = obj.Length;
        var outArray = new T[l];
        state.AddKnownRef(obj, outArray);
        for (var i = 0; i < l; i++)
            outArray[i] = CloneStructInternal<T>(obj[i], state);

        return outArray;
    }

    internal static T[]? Clone1DimArrayClassInternal<T>(T[]? obj, DeepCloneState state)
    {
        // not null from called method, but will check it anyway
        if (obj == null) return null;
        var l = obj.Length;
        var outArray = new T[l];
        state.AddKnownRef(obj, outArray);
        for (var i = 0; i < l; i++)
            outArray[i] = CloneClassFieldInternal<T>(obj[i], state)!;

        return outArray;
    }

    // relatively frequent case. specially handled
    internal static T[,]? Clone2DimArrayInternal<T>(T[,]? obj, DeepCloneState state)
    {
        // not null from called method, but will check it anyway
        if (obj == null) return null;

        // we cannot determine by type multidim arrays (one dimension is possible)
        // so, will check for index here
        var lb1 = obj.GetLowerBound(0);
        var lb2 = obj.GetLowerBound(1);
        if (lb1 != 0 || lb2 != 0)
            return (T[,]) CloneAbstractArrayInternal(obj, state);

        var l1 = obj.GetLength(0);
        var l2 = obj.GetLength(1);
        var outArray = new T[l1, l2];
        state.AddKnownRef(obj, outArray);
        if (DeepClonerSafeTypes.CanReturnSameObject(typeof(T)) && !InterfaceCloneDispatch.ImplementsSelfDeepCloneable(typeof(T)))
        {
            Array.Copy(obj, outArray, obj.Length);
            return outArray;
        }

        if (typeof(T).IsValueType())
        {
            for (var i = 0; i < l1; i++)
                for (var k = 0; k < l2; k++)
                    outArray[i, k] = CloneStructInternal<T>(obj[i, k], state);
        }
        else
        {
            for (var i = 0; i < l1; i++)
                for (var k = 0; k < l2; k++)
                    outArray[i, k] = CloneClassFieldInternal<T>(obj[i, k], state)!;
        }

        return outArray;
    }

    // rare cases, very slow cloning. currently it's ok
    internal static Array? CloneAbstractArrayInternal(Array? obj, DeepCloneState state)
    {
        // not null from called method, but will check it anyway
        if (obj == null) return null;
        var rank = obj.Rank;

        var lengths = Enumerable.Range(0, rank).Select(obj.GetLength).ToArray();

        var lowerBounds = Enumerable.Range(0, rank).Select(obj.GetLowerBound).ToArray();
        var idxes = Enumerable.Range(0, rank).Select(obj.GetLowerBound).ToArray();

        var elementType = obj.GetType().GetElementType();
        var outArray = Array.CreateInstance(elementType, lengths, lowerBounds);

        state.AddKnownRef(obj, outArray);

        // we're unable to set any value to this array, so, just return it
        if (lengths.Any(x => x == 0))
            return outArray;

        if (DeepClonerSafeTypes.CanReturnSameObject(elementType) && !InterfaceCloneDispatch.ImplementsSelfDeepCloneable(elementType))
        {
            Array.Copy(obj, outArray, obj.Length);
            return outArray;
        }

        var ofs = rank - 1;
        while (true)
        {
            var sourceElement = obj.GetValue(idxes);
            object? clonedElement;

            // Declared element type is only known at runtime here; honor
            // IDeepCloneable<elementType> before the runtime-type fallback inside
            // CloneClassInternal.
            if (InterfaceCloneDispatch.TryDeepCloneForType(sourceElement, elementType, out var honoredElement))
            {
                if (honoredElement != null && sourceElement != null)
                    state.AddKnownRef(sourceElement, honoredElement);

                clonedElement = honoredElement;
            }
            else
            {
                clonedElement = CloneClassInternal(sourceElement, state);
            }

            outArray.SetValue(clonedElement, idxes);
            idxes[ofs]++;

            if (idxes[ofs] >= lowerBounds[ofs] + lengths[ofs])
            {
                do
                {
                    if (ofs == 0) return outArray;
                    idxes[ofs] = lowerBounds[ofs];
                    ofs--;
                    idxes[ofs]++;
                } while (idxes[ofs] >= lowerBounds[ofs] + lengths[ofs]);

                ofs = rank - 1;
            }
        }
    }

    internal static Func<T, DeepCloneState, T> GetClonerForValueType<T>() => (Func<T, DeepCloneState, T>)DeepClonerCache.GetOrAddStructAsObject(typeof(T), t => GenerateCloner(t, false));

    private static object? GenerateCloner(Type t, bool asObject)
    {
        if (DeepClonerSafeTypes.CanReturnSameObject(t) && (asObject && !t.IsValueType()))
            return null;

        return DeepClonerExprGenerator.GenerateClonerInternal(t, asObject);
    }

    public static object? CloneObjectTo(object? objFrom, object? objTo, bool isDeep)
    {
        if (objTo == null) return null;

        if (objFrom == null)
            throw new ArgumentNullException("objFrom", "Cannot copy null object to another");
        var type = objFrom.GetType();
        if (!type.IsInstanceOfType(objTo))
            throw new InvalidOperationException("From object should be derived from From object, but From object has type " + objFrom.GetType().FullName + " and to " + objTo.GetType().FullName);
        if (objFrom is string)
            throw new InvalidOperationException("It is forbidden to clone strings");
        var cloner = (Func<object, object, DeepCloneState, object>)(isDeep
            ? DeepClonerCache.GetOrAddDeepClassTo(type, t => ClonerToExprGenerator.GenerateClonerInternal(t, true))
            : DeepClonerCache.GetOrAddShallowClassTo(type, t => ClonerToExprGenerator.GenerateClonerInternal(t, false)));
        if (cloner == null) return objTo;
        return cloner(objFrom, objTo, new DeepCloneState());
    }
}
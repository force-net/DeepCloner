namespace DeepCloner.Core.Helpers;

internal static class ShallowClonerGenerator
{
    public static T? CloneObject<T>(T? obj)
    {
        // Honor a user IShallowCloneable<T> implementation on the root object itself:
        // first for the static type T, then (for values statically typed as
        // object/interfaces) for the runtime type's self-interface. Reentrant
        // delegations to this method from within such an implementation decline
        // honoring and fall through to the MemberwiseClone path below.
        if (InterfaceCloneDispatch.TryShallowClone(obj, out var honored))
            return honored;

        if (obj is not null && InterfaceCloneDispatch.TryShallowCloneForType(obj, obj.GetType(), out var honoredForRuntimeType))
            return (T?)honoredForRuntimeType;

        // this is faster than typeof(T).IsValueType
        if (obj is ValueType)
        {
            if (typeof(T) == obj.GetType())
                return obj;

            // we're here so, we clone value type obj as object type T
            // so, we need to copy it, bcs we have a reference, not real object.
            return (T)ShallowObjectCloner.CloneObject(obj);
        }

        if (ReferenceEquals(obj, null))
            return (T?)(object?)null;

        if (DeepClonerSafeTypes.CanReturnSameObject(obj.GetType()))
            return obj;

        return (T)ShallowObjectCloner.CloneObject(obj);
    }
}
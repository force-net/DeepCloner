using JetBrains.Annotations;

namespace DeepCloner.Core;

/// <summary>
/// A contract for an object that can shallow-clone itself into a specific shape.
/// </summary>
/// <typeparam name="T">The resulting shallow clone type.</typeparam>
[PublicAPI]
public interface IShallowCloneable<out T>
{
    /// <summary>
    /// Shallow-clones the object.
    /// </summary>
    /// <returns>A shallow clone of the object as the type <typeparamref name="T"/>.</returns>
    T ShallowClone();
}
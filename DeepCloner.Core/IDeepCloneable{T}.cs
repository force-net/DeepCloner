using JetBrains.Annotations;

namespace DeepCloner.Core;

/// <summary>
/// A contract for an object that can deep-clone itself into a specific shape.
/// </summary>
/// <typeparam name="T">The resulting deep clone type.</typeparam>
[PublicAPI]
public interface IDeepCloneable<out T>
{
    /// <summary>
    /// Deep-clones the object.
    /// </summary>
    /// <returns>A deep clone of the object as the type <typeparamref name="T"/>.</returns>
    T DeepClone();
}
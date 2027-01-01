using System.Reflection;
using System.Runtime.ConstrainedExecution;

namespace DeepCloner.Core.Tests;

/// <summary>
/// Tests for runtime branches not exercised by the main specs: the safe-type
/// categories in DeepClonerSafeTypes, large-graph state dictionary growth,
/// tuple handling with unsafe elements, and the internal cache-clearing hook.
/// </summary>
[TestFixture]
public class CoverageGapsSpec
{
    public class Child
    {
        public int V;
    }

    public class NativeResource : CriticalFinalizerObject
    {
        public int X;
    }

    // A user type that merely shares the name "CriticalFinalizerObject" (not the
    // framework's), exercising the by-name safe-type fallback.
    public class CriticalFinalizerObject
    {
    }

    public class FakeNativeResource : CriticalFinalizerObject
    {
        public int X;
    }

    [Test]
    public void ReflectionObject_IsReturnedAsIs()
    {
        var property = typeof(string).GetProperty("Length")!;

        var clone = property.DeepClone();

        Assert.That(clone, Is.SameAs(property));
    }

    [Test]
    public void RuntimeType_IsReturnedAsIs()
    {
        var type = typeof(string);

        var clone = ((object)type).DeepClone();

        Assert.That(clone, Is.SameAs(type));
    }

    [Test]
    public void RuntimeTypeHandleArray_IsReturnedAsIs()
    {
        // The array type's own FullName ("System.RuntimeTypeHandle[]") exercises the
        // RuntimeType-prefix safe check, which the seeded exact RuntimeType and
        // RuntimeTypeHandle entries do not reach.
        var handles = new[] { typeof(string).TypeHandle, typeof(int).TypeHandle };

        var clone = handles.DeepClone();

        Assert.That(clone, Is.SameAs(handles));
    }

    [Test]
    public void CriticalFinalizerObjectDerived_IsReturnedAsIs()
    {
        var original = new NativeResource { X = 3 };

        var clone = original.DeepClone();

        Assert.That(clone, Is.SameAs(original));
    }

    [Test]
    public void CriticalFinalizerObjectByName_IsReturnedAsIs()
    {
        var original = new FakeNativeResource { X = 4 };

        var clone = original.DeepClone();

        Assert.That(clone, Is.SameAs(original));
    }

#if !OLDFRAMEWORK
    [Test]
    public void DependencyInjectionServiceCollection_IsReturnedAsIs()
    {
        var type = Type.GetType("Microsoft.Extensions.DependencyInjection.ServiceCollection, Microsoft.Extensions.DependencyInjection");
        Assert.That(type, Is.Not.Null, "Microsoft.Extensions.DependencyInjection should be available transitively via EF Core");

        var instance = Activator.CreateInstance(type!)!;

        Assert.That(instance.DeepClone(), Is.SameAs(instance));
    }

    [Test]
    public void EfConcurrencyDetector_IsReturnedAsIs()
    {
        // The type was removed in modern EF Core versions; the safe-catalog branch
        // for it is legacy/defensive there. Test it only when the type exists.
        var type = Type.GetType("Microsoft.EntityFrameworkCore.Internal.ConcurrencyDetector, Microsoft.EntityFrameworkCore");
        if (type is null)
            Assert.Inconclusive("Microsoft.EntityFrameworkCore.Internal.ConcurrencyDetector is not present in this EF Core version");

        var instance = Activator.CreateInstance(type!, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, null, null)!;

        Assert.That(instance.DeepClone(), Is.SameAs(instance));
    }
#endif

    [Test]
    public void TupleWithUnsafeElement_IsDeepCloned()
    {
        var tuple = Tuple.Create(new Child { V = 7 }, 2);

        var clone = tuple.DeepClone();

        Assert.That(clone, Is.Not.SameAs(tuple));
        Assert.That(clone.Item1, Is.Not.SameAs(tuple.Item1));
        Assert.That(clone.Item1.V, Is.EqualTo(7));
        Assert.That(clone.Item2, Is.EqualTo(2));
    }

    [Test]
    public void LargeGraph_ClonesAllDistinctAndSharedReferences()
    {
        // 200 distinct children, the second half reusing the first half's objects:
        // exercises DeepCloneState's dictionary growth well past its fast path.
        var children = new Child[200];
        for (var i = 0; i < 100; i++)
            children[i] = new Child { V = i };
        for (var i = 100; i < 200; i++)
            children[i] = children[i - 100];

        var clone = children.DeepClone();

        Assert.That(clone, Is.Not.SameAs(children));
        Assert.That(clone.Length, Is.EqualTo(200));
        for (var i = 0; i < 100; i++)
        {
            Assert.That(clone[i], Is.Not.SameAs(children[i]), $"child {i} must be a clone");
            Assert.That(clone[i]!.V, Is.EqualTo(i));
            Assert.That(clone[i + 100], Is.SameAs(clone[i]), $"shared child {i} must stay shared in the clone");
        }
    }

    [Test]
    public void ClearCache_ThenCloningStillWorks()
    {
        var cacheType = typeof(DeepClonerExtensions).Assembly.GetType("DeepCloner.Core.Helpers.DeepClonerCache");
        Assert.That(cacheType, Is.Not.Null);
        var clearCache = cacheType!.GetMethod("ClearCache", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
        Assert.That(clearCache, Is.Not.Null);

        _ = new Child { V = 1 }.DeepClone();
        clearCache!.Invoke(null, null);

        var original = new Child { V = 42 };
        var clone = original.DeepClone();
        Assert.That(clone, Is.Not.SameAs(original));
        Assert.That(clone.V, Is.EqualTo(42));
    }
}

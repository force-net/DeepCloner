# DeepCloner.Core

[![NuGet](https://img.shields.io/nuget/v/DeepCloner.Core)](https://www.nuget.org/packages/DeepCloner.Core)
[![NuGet downloads](https://img.shields.io/nuget/dt/DeepCloner.Core)](https://www.nuget.org/packages/DeepCloner.Core)

A library for cloning .NET objects — deep or shallow — by their internal structure.
No constructors, methods, `Equals`, `GetHashCode` or property accessors of the cloned
object are ever called, so **any** object can be cloned without marking it with
attributes, making it serializable, or implementing a cloning interface. The object
being cloned cannot tell that it was cloned.

It is a modernized fork of [DeepCloner](https://github.com/force-net/DeepCloner/),
using runtime code generation (compiled expression trees, cached per type) so cloning
is as fast as possible.

## Installation

```powershell
Install-Package DeepCloner.Core
```

```bash
dotnet add package DeepCloner.Core
```

### Supported frameworks

- .NET Framework 4.6.2 and higher
- .NET 6.0
- .NET 8.0
- .NET 10.0
- .NET 11.0

## Usage

Add `using DeepCloner.Core;` and call the extension methods on any object.

### Deep cloning

```csharp
using DeepCloner.Core;

var clone = new { Id = 1, Name = "222" }.DeepClone();
```

The whole object graph is copied: every reachable object is cloned, while cyclic
references and references shared between multiple fields are preserved as cycles and
shared references in the clone.

```csharp
public class Tree
{
    public Tree? ParentTree;
}

var t = new Tree();
t.ParentTree = t;

var cloned = t.DeepClone();
Console.WriteLine(cloned.ParentTree == cloned); // True
```

No static type is required for cloning. The runtime type of the value is cloned even
when it is held as `object` or behind an interface, and `null` clones to `null`
without errors:

```csharp
var date = DateTime.Now;
var obj = (object)date;
obj.DeepClone().GetType(); // DateTime

object? nothing = null;
nothing.DeepClone(); // null
```

Arrays (including multi-dimensional and non-zero-based ones) are cloned with their
elements deep-cloned.

### Shallow cloning

`ShallowClone()` copies only the object itself; its fields keep referencing the same
objects:

```csharp
var clone = new { Id = 1, Name = "222" }.ShallowClone();
```

The difference shows when a nested object is mutated through the clone:

```csharp
public class A { public B B = new(); }
public class B { public int X; }

var b = new B { X = 1 };
var a = new A { B = b };

var deepClone = a.DeepClone();
deepClone.B.X = 2;
Console.WriteLine(a.B.X); // 1

var shallowClone = a.ShallowClone();
shallowClone.B.X = 2;
Console.WriteLine(a.B.X); // 2
```

Deep cloning guarantees that changing the clone does not affect the original; shallow
cloning does not, but it is much faster because only one object is copied.

### Cloning into an existing object

`DeepCloneTo` / `ShallowCloneTo` copy onto an existing instance (useful in copy
constructors, wrappers, or when references to the target must be kept):

```csharp
public class Derived : BaseClass
{
    public Derived(BaseClass parent)
    {
        parent.DeepCloneTo(this); // this now has every field from parent
    }
}
```

These two methods require both objects to be classes (they are useless for structs),
and the target must be a real descendant of the source's type (or the same type).
The following compiles but throws at runtime:

```csharp
public class Base { }
public class Derived1 : Base { }
public class Derived2 : Base { }

var b = (Base)new Derived1();
var derived2 = new Derived2();
b.DeepCloneTo(derived2); // throws: Derived1 is not a parent of Derived2
```

### Implementing the cloning interfaces yourself

If you prefer explicit, compile-time cloning contracts, implement
`IDeepCloneable<T>` and/or `IShallowCloneable<T>`:

```csharp
public class Person : IDeepCloneable<Person>
{
    public required string Name;

    public Person DeepClone() =>
        global::DeepCloner.Core.DeepClonerExtensions.DeepClone(this);
}
```

Or let the companion source generator write such implementations for you — see
[DeepCloner.Core.SourceGenerator](https://github.com/adimosh/DeepCloner/blob/develop/DeepCloner.Core.SourceGenerator/README.md).

The runtime extension methods honor these interfaces whenever they clone: if the
object being cloned — the root object, a field value, or an array element —
implements `IDeepCloneable<T>` for the relevant declared type, its `DeepClone()`
is called and its result used (likewise `IShallowCloneable<T>` for
`ShallowClone()`). Honored results are registered in the clone graph, so shared
references stay shared and are cloned only once; a custom implementation wins
even over the safe-type shortcut below. As a safety net, if your `DeepClone()`
delegates back to `DeepClonerExtensions.DeepClone(this)` (as in the example
above), the reentrant inner call automatically falls back to structural cloning
instead of recursing — but note that crossing into a custom implementation
starts a fresh clone graph, so cycle identity *through* custom implementations
is the implementation's own responsibility.

## Details and use cases

Deep cloning is useful for, among others:

- Emulating external services or avoiding deserialization in tests: code that
  received an object from elsewhere can mutate its own clone freely.
- Replacing read-only objects: clone instead of wrapping, then let target code do
  anything with the clone without restrictions.
- Caching/snapshots: keep a private copy that other code cannot change (or that
  cannot change under you).

Known-safe values — primitives, enums, `string`, `DateTime`, `Guid`, comparers,
reflection objects and similar immutable framework types — are shared rather than
cloned, and structs composed only of safe fields are copied by value. Objects bound
to native resources, pointers or COM are cloned like everything else, which can
produce unpredictable results; avoid deep-cloning such objects.

If you need to run code after cloning, wrap the cloning call in your own method and
perform the extra work there — cloning itself calls nothing on the cloned object.

### Performance

Cloning speed is a primary design goal:

- A shallow `MemberwiseClone` baseline is taken first, and only fields that actually
  need deep cloning are overwritten.
- Per-type cloners are generated once (expression trees) and cached.
- Structs, one- and two-dimensional zero-based arrays, and safe types have
  specialized fast paths.
- Reference tracking for cycle detection is optimized for the common cases.

## Author

Created and maintained by **Adrian Mos** ([@adimosh](https://github.com/adimosh/)) —
Mos A Adrian PFA / IX Libraries.

## License

[MIT](https://github.com/adimosh/DeepCloner/blob/develop/LICENSE), as is the original
fork's license ([MIT](https://github.com/force-net/DeepCloner/blob/develop/LICENSE)).

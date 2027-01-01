# DeepCloner Core

[![NuGet DeepCloner.Core](https://img.shields.io/nuget/v/DeepCloner.Core)](https://www.nuget.org/packages/DeepCloner.Core)
[![NuGet DeepCloner.Core downloads](https://img.shields.io/nuget/dt/DeepCloner.Core)](https://www.nuget.org/packages/DeepCloner.Core)
[![NuGet DeepCloner.Core.SourceGenerator](https://img.shields.io/nuget/v/DeepCloner.Core.SourceGenerator)](https://www.nuget.org/packages/DeepCloner.Core.SourceGenerator)
[![NuGet DeepCloner.Core.SourceGenerator downloads](https://img.shields.io/nuget/dt/DeepCloner.Core.SourceGenerator)](https://www.nuget.org/packages/DeepCloner.Core.SourceGenerator)

Libraries for cloning .NET objects by their internal structure — without calling any
constructors or methods on the objects being cloned. This repository contains two
NuGet packages:

| Package | What it is |
| --- | --- |
| [DeepCloner.Core](DeepCloner.Core/README.md) | Runtime cloning: `DeepClone()` / `ShallowClone()` extension methods for *any* object (no marking, no interfaces required), plus `DeepCloneTo` / `ShallowCloneTo`, and the `IDeepCloneable<T>` / `IShallowCloneable<T>` contracts. Cloning uses cached, runtime-generated cloners and preserves cyclic and shared references. |
| [DeepCloner.Core.SourceGenerator](DeepCloner.Core.SourceGenerator/README.md) | Roslyn incremental source generators that *generate* `DeepClone()` / `ShallowClone()` implementations at compile time for `partial` classes implementing those interfaces — no runtime reflection for the generated types (deep cloning still delegates some fields to the runtime extension). |

This is a modernized fork of [DeepCloner](https://github.com/force-net/DeepCloner/),
brought up to supported frameworks (.NET Framework 4.6.2+, .NET 6, .NET 8, .NET 10, .NET 11).

## Installation

```powershell
Install-Package DeepCloner.Core
```

```bash
dotnet add package DeepCloner.Core
```

For compile-time generated implementations, install the source generator package
(it depends on `DeepCloner.Core`, which is pulled in automatically):

```powershell
Install-Package DeepCloner.Core.SourceGenerator
```

```bash
dotnet add package DeepCloner.Core.SourceGenerator
```

(The source generator requires a .NET SDK shipping Roslyn 5.13 or newer.)

## Quick start — runtime cloning (DeepCloner.Core)

```csharp
using DeepCloner.Core;

// Deep-clone any object, no marking needed:
var clone = new { Id = 1, Name = "222" }.DeepClone();

// Cycles and shared references are preserved:
public class Tree { public Tree? ParentTree; }

var t = new Tree();
t.ParentTree = t;
var clonedTree = t.DeepClone();
Console.WriteLine(clonedTree.ParentTree == clonedTree); // True

// The runtime type is cloned even through object/interface references:
object obj = DateTime.Now;
obj.DeepClone().GetType(); // DateTime

// Shallow cloning copies only the object itself:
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

Clone onto an existing instance with `DeepCloneTo` / `ShallowCloneTo` (for copy
constructors and wrappers; the target must be a real descendant of the source type):

```csharp
public class Derived : BaseClass
{
    public Derived(BaseClass parent)
    {
        parent.DeepCloneTo(this); // this now has every field from parent
    }
}
```

See the [DeepCloner.Core README](DeepCloner.Core/README.md) for the full runtime
documentation.

## Quick start — generated cloning (DeepCloner.Core.SourceGenerator)

Declare the method `partial` with no body and let the generator write it:

```csharp
using DeepCloner.Core;

public partial class Person : IDeepCloneable<Person>
{
    public partial Person DeepClone();

    public required string Name;
    public Address? HomeAddress;
}

public partial class Address : IDeepCloneable<Address>
{
    public partial Address DeepClone();
    public required string Street;
}

var person = new Person { Name = "Ada", HomeAddress = new Address { Street = "Main Street" } };
var clone = person.DeepClone(); // generated: new Person with a new Address
```

Shallow cloning is generated the same way from `IShallowCloneable<T>`:

```csharp
public partial class Person : IShallowCloneable<Person>
{
    public partial Person ShallowClone();
    // ... fields ...
}

var copy = person.ShallowClone(); // generated via MemberwiseClone: fields shared as-is
```

Generated implementations never run user constructors, getters or setters, and a
handwritten implementation in another partial part always takes precedence over
generation. See the
[DeepCloner.Core.SourceGenerator README](DeepCloner.Core.SourceGenerator/README.md)
for how the generated code works, its requirements and limitations.

## Details

- Objects are copied by their internal structure. Constructors, methods, `Equals`,
  `GetHashCode` and property accessors are **not** called, so a cloned object cannot
  detect that it is a clone, throw during cloning, or return invalid data because of
  cloning logic. Avoid deep-cloning objects bound to native resources or pointers.
- Known-safe values (primitives, enums, `string`, `DateTime`, `Guid`, built-in
  comparers, reflection objects, …) are shared rather than cloned; structs composed
  only of safe fields are copied by value; arrays get specialized handling.
- User implementations of `IDeepCloneable<T>`/`IShallowCloneable<T>` are honored
  by the runtime extensions (root object, fields and array elements), with a
  reentrancy guard so implementations delegating back to the extensions fall back
  to structural cloning instead of recursing.
- Performance: a `MemberwiseClone` baseline is taken first and only fields that need
  deep cloning are overwritten; per-type cloners are generated once and cached
  (runtime) or emitted at compile time (source generator).
- Typical uses: test doubles and deserialization-free object graphs, replacing
  read-only objects with mutable clones, caching/snapshotting data against mutation
  by other code, and fast light copies via shallow cloning.

## Further documentation

- [How the source generators work](doc/deepcloningsourcegenerators.md) —
  developer documentation for `DeepCloneableGenerator` and
  `ShallowCloneableGenerator`: candidate discovery, generated-vs-user implementation
  provenance, the generated deep/shallow clone code, limitations, and how to extend
  or test the generators.
- [How the cloning extensions work](doc/deepcloningextensions.md) — developer
  documentation for the runtime: expression-tree cloners, caching, cycle tracking,
  the safe-types catalog, array/tuple handling, and clone-to semantics.
- [DeepCloner.Core README](DeepCloner.Core/README.md) and
  [DeepCloner.Core.SourceGenerator README](DeepCloner.Core.SourceGenerator/README.md)
  — end-user documentation shipped in the NuGet packages.

## Author

Created and maintained by **Adrian Mos** ([@adimosh](https://github.com/adimosh/)) —
[Mos A Adrian PFA](https://pfa.adrianmos.eu/) / IX Libraries.

## License

[MIT](https://github.com/adimosh/DeepCloner/blob/develop/LICENSE), as is the original
fork's license ([MIT](https://github.com/force-net/DeepCloner/blob/develop/LICENSE)).

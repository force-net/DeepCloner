# Deep cloning in the extensions — developer documentation

This document explains how the runtime cloning extensions in
[`DeepCloner.Core`](../DeepCloner.Core/DeepClonerExtensions.cs) work internally:
the public entry points, the per-type expression-tree cloners they generate and
cache, cycle/reference tracking, the safe-types catalog, and the array, tuple and
clone-to special cases. It is aimed at developers maintaining or extending the
runtime. For compile-time generated cloning see
[deepcloningsourcegenerators.md](deepcloningsourcegenerators.md); for end-user
documentation see the [package README](../DeepCloner.Core/README.md).

## Public entry points

All public API surface is the four extension methods in
[`DeepClonerExtensions`](../DeepCloner.Core/DeepClonerExtensions.cs):

| Method | Implementation | Semantics |
| --- | --- | --- |
| `DeepClone<T>(this T obj)` ([line 15](../DeepCloner.Core/DeepClonerExtensions.cs#L15)) | `DeepClonerGenerator.CloneObject` | Deep copy of the whole reachable graph in one call |
| `ShallowClone<T>(this T obj)` ([line 34](../DeepCloner.Core/DeepClonerExtensions.cs#L34)) | `ShallowClonerGenerator.CloneObject` | `MemberwiseClone` only (shared/safe values returned as-is) |
| `DeepCloneTo<TFrom,TTo>(this TFrom from, TTo to)` ([line 22](../DeepCloner.Core/DeepClonerExtensions.cs#L22)) | `DeepClonerGenerator.CloneObjectTo(..., isDeep: true)` | Deep-copies fields onto an existing instance |
| `ShallowCloneTo<TFrom,TTo>(this TFrom from, TTo to)` ([line 29](../DeepCloner.Core/DeepClonerExtensions.cs#L29)) | `DeepClonerGenerator.CloneObjectTo(..., isDeep: false)` | Copies fields by reference onto an existing instance |

Typical usage:

```csharp
using DeepCloner.Core;

var clone = anything.DeepClone();          // any object, arrays and null included
var shallow = anything.ShallowClone();

public class Derived : BaseClass
{
    public Derived(BaseClass parent)
    {
        parent.DeepCloneTo(this);          // copy-constructor helper
    }
}
```

Cloning is by **internal structure**: fields are read and written directly
(expression-tree `Field` access in cloners, `FieldInfo`s only where a field is
`readonly` in clone-to mode). No user constructor (one exception: tuples, below),
method, property accessor, `Equals` or `GetHashCode` of a cloned object is ever
invoked; reference identity is tracked with `RuntimeHelpers.GetHashCode` +
`ReferenceEquals`, never user equality.

## Deep cloning pipeline

[`DeepClonerGenerator.CloneObject`](../DeepCloner.Core/Helpers/DeepClonerGenerator.cs#L5)
dispatches on the value:

- **Value types:** if the static type matches the runtime type and the type is
  "safe" (below), the value is returned as-is; otherwise the struct is cloned
  field-by-field by a cached struct cloner
  (`CloneStructInternal`, unboxing when the value arrived as `object`).
- **Reference types:** `CloneClassRoot` handles `null` (returns `null`), looks up
  (or generates and caches) the per-type cloner delegate, and invokes it with a
  fresh [`DeepCloneState`](../DeepCloner.Core/Helpers/DeepCloneState.cs) for this
  root call. A cached `null` cloner means "safe type" — the instance is returned
  as-is.

For nested references, generated cloners call back into
`CloneClassInternal`/`CloneStructInternal` with the **same** `DeepCloneState`, so
reference identity is tracked across the whole graph of one root call — and only
that call: each top-level `DeepClone()` starts a new state.

### Per-type cloner generation

Cloners are ordinary compiled delegates built from expression trees in
[`DeepClonerExprGenerator.GenerateProcessMethod`](../DeepCloner.Core/Helpers/DeepClonerExprGenerator.cs#L39)
and cached per runtime type in
[`DeepClonerCache`](../DeepCloner.Core/Helpers/DeepClonerCache.cs)
(five `ConcurrentDictionary` caches — class cloners, deep/shallow clone-to cloners,
struct-as-object cloners, and `(from,to)` convertors — with a fast `TryGetValue`
path and a `lock (type)` slow path so each type is generated once; generation is
therefore thread-safe after first use).

For a class type, the generated expression body is conceptually:

```csharp
// (T)from.MemberwiseClone(), then per-field overwrites for unsafe fields:
var to = (T)from.MemberwiseClone();
state.AddKnownRef(from, to);                 // register BEFORE descending (cycles)
foreach field in all declared fields (walked up the hierarchy):
    if (DeepClonerSafeTypes.CanReturnSameObject(field.FieldType)) continue; // baseline already correct
    to.Field = CloneClassFieldInternal<FieldType>(from.Field, state); // reference fields (honors the interface)
    // or CloneStructInternal<FieldType>(from.Field, state)      // value fields
return to;
```

Details that matter when modifying it:

- `MemberwiseClone` is invoked through the *private* `object.MemberwiseClone`
  method obtained by reflection (`GetPrivateMethod`), bypassing any shadowing —
  this is the shallow baseline that makes `readonly` fields, auto-property
  backing fields and private base fields start out correctly copied.
- Fields are enumerated level by level (`GetDeclaredFields`, `DeclaredOnly`),
  stopping at `ContextBoundObject`.
- **Readonly fields** in deep cloners are written with `FieldInfo.SetValue`
  (the comment in the code notes this is sufficient on current runtimes).
  The older "hardcore" path — temporarily clearing the `InitOnly` bit in the
  field's attributes under a lock, then restoring it —
  [`ForceSetField`](../DeepCloner.Core/Helpers/DeepClonerExprGenerator.cs#L19),
  is used by the clone-to generator (below).
- Safe fields are skipped entirely: the baseline copy already has the right value,
  which is both the main optimization and the reason sharing immutable/safe
  instances is correct.

### Cycle and shared-reference tracking

[`DeepCloneState`](../DeepCloner.Core/Helpers/DeepCloneState.cs) maps source
references to their clones for one root operation:

- The first three mappings live in a fixed inline array checked by
  `ReferenceEquals` (the common small-graph fast path); beyond that, a small
  custom hash table (`MiniDictionary`, reference-identity hash via
  `RuntimeHelpers.GetHashCode`, prime-sized buckets) takes over.
- `CloneClassInternal` consults `GetKnownRef` *before* invoking a cloner, and
  cloners register `from → to` immediately after `MemberwiseClone` — together
  these preserve cycles (`clone.Parent == clone`) and shared references
  (two fields pointing at one object point at one clone).
- State is per root call and not synchronized: a single `DeepClone()` operation
  is single-threaded by construction; concurrent operations use independent
  states and only share the immutable cached cloners.

## Safe types

[`DeepClonerSafeTypes.CanReturnSameObject`](../DeepCloner.Core/Helpers/DeepClonerSafeTypes.cs#L190)
decides whether an instance may be shared instead of cloned. Results are memoized
in a `ConcurrentDictionary<Type,bool>` (`KnownTypes`, seeded with primitives,
`string`, `DateTime`/`DateTimeOffset`/`DateOnly`/`TimeOnly`, `IntPtr`/`UIntPtr`,
`Guid`, `DBNull` and the built-in `StringComparer` instances), and
`CanReturnSameType` additionally treats as safe:

- enums and **pointers** (blindly copied/shared — nothing better exists),
- types with a `null` `FullName` (e.g. generic parameters),
- `System.Reflection.*` types from the core reflection assembly, `RuntimeType`
  and type handles,
- `CriticalFinalizerObject` subclasses and COM objects (native resources must
  not be duplicated),
- types in `Microsoft.Extensions.DependencyInjection.*` and EF Core's
  `ConcurrencyDetector` (cloning these breaks the host),
- the framework's default `EqualityComparer<T>` implementations named in the code.

For structs, safety is computed recursively: a struct is safe iff every field
type is safe (with a visiting set to break recursive struct references); classes
are unsafe by default. This catalog is the runtime counterpart of the source
generator's compile-time safe set — the generator only shares the exact,
guaranteed-safe declared types and delegates everything else back here, where the
*runtime* type is known (see
[deepcloningsourcegenerators.md](deepcloningsourcegenerators.md)).

## Arrays and tuples

Arrays are handled before the general class path
([`GenerateProcessArrayMethod`](../DeepCloner.Core/Helpers/DeepClonerGenerator.cs#L159),
[array helpers](../DeepCloner.Core/Helpers/DeepClonerGenerator.cs#L67)):

- **1-D zero-based:** a new array is created and registered in the state first;
  elements are then `Array.Copy`-ed (safe element types), cloned via the struct
  cloner (value elements), or cloned via `CloneClassInternal` (reference
  elements).
- **2-D zero-based:** specialized loop with the same three-way split.
- **Other shapes** (rank ≠ 1/2, non-zero lower bounds): created via
  `Array.CreateInstance(elementType, lengths, lowerBounds)` and filled by an
  index-walk with `GetValue`/`SetValue`; zero-length dimensions short-circuit.

Arrays register themselves in the state before elements are cloned, so an array
that (indirectly) references itself clones correctly.

**Tuples** (`System.Tuple\`N`, fewer than 10 type arguments, all safe) are the
one place a constructor *is* used: the tuple cloner rebuilds the value through
its public constructor from its `ItemN` properties
([`GenerateProcessTupleMethod`](../DeepCloner.Core/Helpers/DeepClonerExprGenerator.cs#L196)),
because a tuple's fields cannot be overwritten after `MemberwiseClone` in the
general way. Non-qualifying tuples fall through to the general field cloner.

## Shallow cloning (runtime)

[`ShallowClonerGenerator.CloneObject`](../DeepCloner.Core/Helpers/ShallowClonerGenerator.cs#L5):

- a value whose static and runtime types match is returned as-is; a boxed value
  is copied via the shallow cloner (unboxing copy);
- `null` returns `null`; safe reference types return the same instance;
- everything else goes through
  [`ShallowObjectCloner`](../DeepCloner.Core/Helpers/ShallowObjectCloner.cs),
  which compiles the private `MemberwiseClone` call into a cached
  `Func<object,object>` once (static constructor) and reuses it.

No per-field work happens: that is precisely the shallow contract, and it also
covers fields the deep generator cannot enumerate (event backing fields,
cross-assembly private base fields).

## Cloning onto an existing object (`DeepCloneTo` / `ShallowCloneTo`)

[`CloneObjectTo`](../DeepCloner.Core/Helpers/DeepClonerGenerator.cs#L202)
validates the contract first: a `null` target returns `null`; a `null` source
throws `ArgumentNullException`; a source `string` is rejected; and the target
must satisfy `source.GetType().IsInstanceOfType(target)` — the target must be a
real descendant of the source's runtime type (or the same type), otherwise
`InvalidOperationException`. Structs are rejected by the clone-to generator
itself ("Operation is valid only for reference types").

Cloners for this mode come from
[`ClonerToExprGenerator`](../DeepCloner.Core/Helpers/ClonerToExprGenerator.cs#L15)
and are cached in the deep-to/shallow-to caches. Per field
(walked up the hierarchy like deep cloning):

- deep mode + unsafe field type: `CloneClassInternal`/`CloneStructInternal`
  with the shared state (the `(from, to)` pair is registered first for cycle
  handling); readonly fields go through `ForceSetField`;
- otherwise (shallow mode, or safe fields in deep mode): plain field-to-field
  assignment.

Clone-to array variants copy into the *existing* target array, bounded by
`Math.Min(source.Length, target.Length)` per dimension, throw on rank mismatch,
and use the abstract index-walk for exotic shapes.

Note the asymmetry with the deep cloner: in clone-to mode `readonly` fields use
`ForceSetField` (temporarily clearing `InitOnly` on the `FieldInfo` under a lock,
setting the value, restoring the attribute), whereas deep cloners use plain
`FieldInfo.SetValue`. Keep both paths in mind when touching readonly handling.

## Honoring `IDeepCloneable<T>` / `IShallowCloneable<T>`

Whenever the extensions clone a value whose type implements the cloning
interfaces, the user implementation wins over structural cloning. Dispatch is
centralized in
[`InterfaceCloneDispatch`](../DeepCloner.Core/Helpers/InterfaceCloneDispatch.cs):

- **Root:** `DeepClone<T>` first tries `value is IDeepCloneable<T>` (covariance of
  `IDeepCloneable<out T>` makes this also match values seen as `object`/base
  types when their runtime type implements its self-interface). `ShallowClone<T>`
  does the same for `IShallowCloneable<T>`, plus a runtime-type reflection
  fallback (`IShallowCloneable<T>` is invariant, so the generic check alone would
  miss `object`-typed values).
- **Fields (deep):** generated cloners call
  `CloneClassFieldInternal<FieldType>` for class fields, which checks
  `IDeepCloneable<FieldType>` for the *declared* field type (polymorphic values
  included), then falls back to `CloneClassInternal`, which itself honors
  `IDeepCloneable<runtime type>` via reflection for call sites without a declared
  type (clone-to abstract arrays). Struct fields go through
  `CloneStructInternal<T>`, which honors `IDeepCloneable<T>` *before* the
  safe-type shortcut — including otherwise-safe structs, which the expression
  generators therefore no longer skip when they implement the interface
  (`ImplementsSelfDeepCloneable` at cloner-generation time). Array elements take
  the same paths (1-D/2-D helpers use the declared element type; abstract arrays
  check the declared element type at runtime first).
- **Clone-to:** deep clone-to honors interfaces on fields/elements exactly like
  deep cloning (the honored result is written onto the existing target, through
  `ForceSetField` for readonly fields). The root of a clone-to operation is
  *never* honored — its contract is to copy onto the given target. Shallow
  clone-to never honors (it copies references as-is by definition).
- **Registration:** honored results are registered in the current
  `DeepCloneState` (before any further field cloning), so a shared honored
  object is `DeepClone()`d once and reused, and cycles back to already-cloned
  objects return the known clone. A custom result of `null` or `this` is used
  as-is. Custom exceptions propagate.
- **Reentrancy guard:** honored calls are tracked in a `[ThreadStatic]`
  reference-identity set. If the same object re-enters `DeepClone()` while its
  own implementation is executing — the documented delegation pattern
  `DeepClone() => DeepClonerExtensions.DeepClone(this)` — honoring is declined
  for the inner call and structural cloning takes over, so delegation works
  instead of recursing forever. Struct values are guarded by their boxed
  identity, which does not reliably detect reentry across boxes; struct
  implementations must clone manually rather than delegate on `this`.

`ShallowClone()` honors only `IShallowCloneable<T>` (at the root; shallow
cloning has no per-field traversal), and deep cloning never honors
`IShallowCloneable<T>` — the two interface families are not interchangeable.

## Thread-safety summary

- Cloner caches: `ConcurrentDictionary` + per-type lock during generation;
  compiled cloners are stateless and safe to invoke concurrently.
- `DeepCloneState` instances are per-operation and must not be shared.
- The interface-honoring reentrancy guard is `[ThreadStatic]` reference-identity
  sets (one per clone kind); entries exist only for the duration of a custom
  `DeepClone()`/`ShallowClone()` call on that thread.
- `ForceSetField` serializes attribute toggling on the shared `FieldInfo` with a
  lock (clone-to readonly path only).

## Limitations and sharp edges

- Object types bound to native resources, pointers, COM or transparent proxies
  (`ContextBoundObject` hierarchies stop the field walk) can produce unpredictable
  results when deep-cloned; several of these categories are deliberately treated
  as safe/shared instead (see safe types).
- Delegates and other objects whose identity lives in runtime internals are
  `MemberwiseClone`d like everything else; their targets/method pointers are
  shared — treat such fields as shallow unless you wrap them.
- `DeepCloneTo`/`ShallowCloneTo` mutate the target in place, including its
  `readonly` fields (via the mechanisms above); there is no rollback if cloning
  throws part-way (e.g. a user `Equals` is never called, but an out-of-memory or
  stack-overflow during graph traversal can leave a half-copied target).
- Honored custom implementations start a fresh clone graph (they take no
  `DeepCloneState`), so cycle/shared-reference identity is preserved only up to
  the boundary where a custom `DeepClone()` takes over (see the honoring section
  below). Struct implementations cannot be reentrancy-guarded by reference
  identity (boxing), so a struct `DeepClone()` must not delegate to the extension
  on itself.

## Extending or modifying the runtime

- **Safe catalog:** edit `DeepClonerSafeTypes` — add exact types to the
  `KnownTypes` initializer, or a category rule in `CanReturnSameType`. Remember
  results are cached process-wide (`TryAdd` races are benign by design) and that
  the source generator mirrors a *subset* of this catalog at compile time.
- **Field handling:** deep cloning and clone-to have parallel generators
  (`DeepClonerExprGenerator.GenerateProcessMethod` vs.
  `ClonerToExprGenerator.GenerateProcessMethod`). A change to "how a field is
  copied" usually needs both places, plus the array helpers in both files.
- **Array handling:** dispatch lives in `GenerateProcessArrayMethod` in both
  generator classes; the element-copy helpers are
  `Clone1DimArray*Internal` / `Clone2DimArrayInternal` /
  `CloneAbstractArrayInternal`.
- **Caching:** `DeepClonerCache.ClearCache()` exists for tests that flip
  safe/unsafe variants; production code never needs it.
- **Reflection utilities:** `Helpers/ReflectionHelper.cs` holds the small
  `Type`/`FieldInfo` extension helpers used throughout; `StaticMethodInfos.cs`
  caches the `MethodInfo`s the expression generation calls.

## Tests

Runtime behaviour is covered by [`DeepCloner.Core.Tests`](../DeepCloner.Core.Tests/SimpleObjectSpec.cs)
(simple objects, inheritance, generics, arrays, constructors, loops, shallow
cloning, system types, specific scenarios):

```bash
dotnet test DeepCloner.Core.Tests/DeepCloner.Core.Tests.csproj -f net11.0
dotnet test DeepCloner.Core.Tests/DeepCloner.Core.Tests.csproj -f net10.0
```

Generator-produced cloning (which delegates back to these extensions for
non-generated field types) is covered separately in
[`DeepCloner.Core.Generator.Tests`](../DeepCloner.Core.Generator.Tests/GeneratorTestHelpers.cs);
see [deepcloningsourcegenerators.md](deepcloningsourcegenerators.md).

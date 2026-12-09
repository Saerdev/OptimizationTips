### Cache component references in `Start`

The structure barely changes. `Component` gets a second virtual method, `Start()`, which the prefab calls once after it has added all the components. Each behaviour looks up its neighbours there and keeps the references in fields:

```csharp
public override void Start()
{
    transform = Owner.GetComponent<Transform>();
    velocity = Owner.GetComponent<Velocity>();
}
```

`Update` then uses `transform` and `velocity` directly. `Health` does the same for the `SpawnPoint`, `Transform` and `Velocity` it needs when a slime dies. `GetComponent` itself is unchanged: it now runs about 24,000 times while the level loads (more than before, since every reference is fetched up front), and then never again, instead of 16,000 times **every frame**.

| Per frame, 20,000 entities | Level 1 | Level 2 |
|---|---|---|
| `GetComponent` calls | ≈ 16,000 | 0 |
| Iterator objects allocated | ≈ 16,000 | 0 |
| `Update` calls on components | ≈ 99,000 | ≈ 99,000 |

Native time drops from about 1.4 to about **0.4 ms per frame**. This is the single most common performance tip for Unity code, and it's worth knowing why it works: a lookup that searches a list is cheap once, but code in `Update` doesn't run once.

### What it costs

A cached reference is a promise that the component will still be there. If a component can be removed or replaced at run time (a slime that loses its `Velocity` when it's frozen, say), every behaviour holding a reference to it now points at a stale object. Real engines deal with that through events such as "component removed", or by re-validating in `Update`, which brings part of the cost back.

### What's still slow

All 99,000 `Update` calls still happen every frame. 88,000 of them go to data components that inherit an empty method, including four on each of 15,000 rocks that never do anything. Each call is a virtual dispatch on a different heap object, and the data a behaviour does need is still in other objects, one pointer away.

You could fix the empty calls inside this design: keep a list of only the components that have behaviour, like Unity does with the scripts that define `Update`. But the remaining 11,000 calls would still each read data out of two or three separate objects. Level 3 changes the structure instead: it takes the data out of the objects altogether.

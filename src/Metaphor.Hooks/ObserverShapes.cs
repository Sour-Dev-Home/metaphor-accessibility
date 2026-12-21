// Both packages name an IReloadedHooks; the loader's controller is this one (as the template aliases it).
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;

namespace Metaphor.Hooks;

// The shapes a hook observes through (#88, architecture rule 14). A hook implements exactly one; the loader hooks the
// function with the adapter for that shape (PassThrough), which hands each call to Observe and then calls the original
// unchanged.
// Every argument is pointer-sized (rule 9); a double travels in an xmm register and stays a double. Every adapter
// returns rax, so a shape fits only a function returning an integer, a pointer or nothing: a float or double return
// (xmm0) needs a shape of its own. Evidence that one shared non-generic delegate per shape hooks a native function
// through Reloaded.Hooks: docs/raw-sources/shared-delegate-hook-spike-2026-11-16.md and
// docs/raw-sources/shared-delegate-hook-spike-shapes-2026-11-16.md.

/// <summary>A hook on a function of three pointer-sized arguments. A function that returns nothing fits too: the
/// adapter hands back whatever it left in rax, which its caller ignores.</summary>
internal interface IObserves3
{
    void Observe(nint first, nint second, nint third);
}

/// <summary>A hook on a function of three pointer-sized arguments that looks at the game both before and after the
/// original runs (#1759): <see cref="Observe"/> runs before it and hands back what to run once it has returned, or null.
/// </summary>
internal interface IObserves3Around
{
    Action? Observe(nint first, nint second, nint third);
}

/// <summary>A hook on a function of four pointer-sized arguments.</summary>
internal interface IObserves4
{
    void Observe(nint first, nint second, nint third, nint fourth);
}

/// <summary>A hook on a function of five pointer-sized arguments.</summary>
internal interface IObserves5
{
    void Observe(nint first, nint second, nint third, nint fourth, nint fifth);
}

/// <summary>A hook on a function of six pointer-sized arguments (the last two on the stack).</summary>
internal interface IObserves6
{
    void Observe(nint first, nint second, nint third, nint fourth, nint fifth, nint sixth);
}

/// <summary>A hook on a function of seven pointer-sized arguments (the last three on the stack), observed before the
/// original and told when it has returned.</summary>
internal interface IObserves7
{
    void Observe(nint first, nint second, nint third, nint fourth, nint fifth, nint sixth, nint seventh);

    void Returned();
}

/// <summary>A hook on a function of one pointer-sized argument that wants what it returned: observed after the
/// original runs, with its <c>rax</c>.</summary>
internal interface IObserves1WithResult
{
    void Observe(nint first, nint result);
}

/// <summary>A hook on a function of one pointer-sized argument then a <c>double</c>, or a <c>float</c>, which travels in
/// the same <c>xmm1</c> and is passed on untouched (#750).</summary>
internal interface IObserves2WithDouble
{
    void Observe(nint first, double second);
}

/// <summary>A hook on a function of two pointer-sized arguments, a <c>double</c>, then one more.</summary>
internal interface IObserves4WithDouble
{
    void Observe(nint first, nint second, double third, nint fourth);
}

/// <summary>A hook on a function of three pointer-sized arguments, a <c>double</c>, then one more.</summary>
internal interface IObserves5WithDouble
{
    void Observe(nint first, nint second, nint third, double fourth, nint fifth);
}

/// <summary>A hook on a function of up to four pointer-sized arguments that also sees what it returned: the adapter calls
/// the original first, then hands <c>Observe</c> the arguments as they were passed and the original's rax. A function
/// of fewer arguments fits too: the registers it doesn't read pass through unchanged and the observer ignores them.
/// </summary>
internal interface IObserves4WithResult
{
    void Observe(nint first, nint second, nint third, nint fourth, nint result);
}

/// <summary>A hook on a function of six pointer-sized arguments (the last two on the stack) that reads what it wrote:
/// the adapter calls the original first, passing all six on, then hands <c>Observe</c> the arguments as they were passed
/// and the original's rax (#247). A function of more than four arguments needs a shape that passes them all, since the
/// original reads the rest from the stack its caller built.</summary>
internal interface IObserves6WithResult
{
    void Observe(nint first, nint second, nint third, nint fourth, nint fifth, nint sixth, nint result);
}

/// <summary>A hook that changes what the game does (#58), rule 14's exception: it implements this instead of a shape,
/// and hooks its function itself. <see cref="Activate"/> must store the hook in a field before activating it, guard its
/// callback with a catch-all and always call the original (rules 8–11).</summary>
internal interface IChangesBehaviour
{
    /// <summary>Hooks the function at <paramref name="address"/>. Called at most once, by the loader.</summary>
    void Activate(IReloadedHooks hooks, nint address);
}

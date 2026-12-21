using System.Diagnostics.CodeAnalysis;
using Reloaded.Hooks.Definitions;
// Both packages name an IReloadedHooks; the loader's controller is this one (as the template aliases it).
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;

namespace Metaphor.Hooks;

/// <summary>The hook loader's pass-through adapters (#88): the code every hook used to repeat. Each keeps its callback
/// in a field, creates the hook, stores it before activating it (rule 11), guards the observer with a catch-all, and
/// always calls the original. The loader keeps each adapter alive, and with it the hook it serves (rule 11 in
/// docs/coding-standards.md says why).</summary>
[SuppressMessage("Design", "CA1031", Justification = "An exception must never cross back into the game.")]
internal abstract class PassThrough
{
    private PassThrough(IGameHook hook) => Hook = hook;

    /// <summary>The hook this adapter hands each call to.</summary>
    public IGameHook Hook { get; }

    /// <summary>The adapter for the shape <paramref name="hook"/> observes, or null if it observes none.</summary>
    public static PassThrough? For(IGameHook hook) => hook switch
    {
        IObserves3 observer => new Adapter3(hook, observer),
        IObserves3Around observer => new Adapter3Around(hook, observer),
        IObserves4 observer => new Adapter4(hook, observer),
        IObserves5 observer => new Adapter5(hook, observer),
        IObserves6 observer => new Adapter6(hook, observer),
        IObserves7 observer => new Adapter7(hook, observer),
        IObserves1WithResult observer => new Adapter1WithResult(hook, observer),
        IObserves2WithDouble observer => new Adapter2WithDouble(hook, observer),
        IObserves4WithDouble observer => new Adapter4WithDouble(hook, observer),
        IObserves5WithDouble observer => new Adapter5WithDouble(hook, observer),
        IObserves4WithResult observer => new Adapter4WithResult(hook, observer),
        IObserves6WithResult observer => new Adapter6WithResult(hook, observer),
        IChangesBehaviour changer => new SelfHooked(hook, changer),
        _ => null,
    };

    /// <summary>Hands the hook the addresses of the functions it calls, then hooks the function at
    /// <paramref name="address"/>. Called at most once.</summary>
    public void Install(IReloadedHooks hooks, nint address, IReadOnlyDictionary<string, nint> calls)
    {
        Hook.UseCalls(calls);
        Activate(hooks, address);
    }

    private protected abstract void Activate(IReloadedHooks hooks, nint address);

    /// <summary>Not an adapter: hands the hooking to a hook that changes behaviour, so the loader still keeps it alive.
    /// </summary>
    private sealed class SelfHooked(IGameHook hook, IChangesBehaviour changer) : PassThrough(hook)
    {
        private protected override void Activate(IReloadedHooks hooks, nint address) => changer.Activate(hooks, address);
    }

    private sealed class Adapter3 : PassThrough
    {
        private delegate nint Function(nint first, nint second, nint third);

        private readonly IObserves3 observer;
        private readonly Function callback;
        private IHook<Function>? hook;

        public Adapter3(IGameHook hook, IObserves3 observer)
            : base(hook)
        {
            this.observer = observer;
            callback = OnCall;
        }

        private protected override void Activate(IReloadedHooks hooks, nint address)
        {
            // Stored before it goes live (rule 11).
            hook = hooks.CreateHook(callback, address);
            hook.Activate();
        }

        private nint OnCall(nint first, nint second, nint third)
        {
            try
            {
                observer.Observe(first, second, third);
            }
            catch (Exception)
            {
            }
            return hook!.OriginalFunction(first, second, third);
        }
    }

    private sealed class Adapter3Around : PassThrough
    {
        private delegate nint Function(nint first, nint second, nint third);

        private readonly IObserves3Around observer;
        private readonly Function callback;
        private IHook<Function>? hook;

        public Adapter3Around(IGameHook hook, IObserves3Around observer)
            : base(hook)
        {
            this.observer = observer;
            callback = OnCall;
        }

        private protected override void Activate(IReloadedHooks hooks, nint address)
        {
            hook = hooks.CreateHook(callback, address);
            hook.Activate();
        }

        private nint OnCall(nint first, nint second, nint third)
        {
            Action? after = null;
            try
            {
                after = observer.Observe(first, second, third);
            }
            catch (Exception)
            {
            }
            var result = hook!.OriginalFunction(first, second, third);
            try
            {
                after?.Invoke();
            }
            catch (Exception)
            {
            }
            return result;
        }
    }

    private sealed class Adapter4 : PassThrough
    {
        private delegate nint Function(nint first, nint second, nint third, nint fourth);

        private readonly IObserves4 observer;
        private readonly Function callback;
        private IHook<Function>? hook;

        public Adapter4(IGameHook hook, IObserves4 observer)
            : base(hook)
        {
            this.observer = observer;
            callback = OnCall;
        }

        private protected override void Activate(IReloadedHooks hooks, nint address)
        {
            hook = hooks.CreateHook(callback, address);
            hook.Activate();
        }

        private nint OnCall(nint first, nint second, nint third, nint fourth)
        {
            try
            {
                observer.Observe(first, second, third, fourth);
            }
            catch (Exception)
            {
            }
            return hook!.OriginalFunction(first, second, third, fourth);
        }
    }

    private sealed class Adapter5 : PassThrough
    {
        private delegate nint Function(nint first, nint second, nint third, nint fourth, nint fifth);

        private readonly IObserves5 observer;
        private readonly Function callback;
        private IHook<Function>? hook;

        public Adapter5(IGameHook hook, IObserves5 observer)
            : base(hook)
        {
            this.observer = observer;
            callback = OnCall;
        }

        private protected override void Activate(IReloadedHooks hooks, nint address)
        {
            hook = hooks.CreateHook(callback, address);
            hook.Activate();
        }

        private nint OnCall(nint first, nint second, nint third, nint fourth, nint fifth)
        {
            try
            {
                observer.Observe(first, second, third, fourth, fifth);
            }
            catch (Exception)
            {
            }
            return hook!.OriginalFunction(first, second, third, fourth, fifth);
        }
    }

    private sealed class Adapter6 : PassThrough
    {
        private delegate nint Function(nint first, nint second, nint third, nint fourth, nint fifth, nint sixth);

        private readonly IObserves6 observer;
        private readonly Function callback;
        private IHook<Function>? hook;

        public Adapter6(IGameHook hook, IObserves6 observer)
            : base(hook)
        {
            this.observer = observer;
            callback = OnCall;
        }

        private protected override void Activate(IReloadedHooks hooks, nint address)
        {
            hook = hooks.CreateHook(callback, address);
            hook.Activate();
        }

        private nint OnCall(nint first, nint second, nint third, nint fourth, nint fifth, nint sixth)
        {
            try
            {
                observer.Observe(first, second, third, fourth, fifth, sixth);
            }
            catch (Exception)
            {
            }
            return hook!.OriginalFunction(first, second, third, fourth, fifth, sixth);
        }
    }

    private sealed class Adapter7 : PassThrough
    {
        private delegate nint Function(
            nint first, nint second, nint third, nint fourth, nint fifth, nint sixth, nint seventh);

        private readonly IObserves7 observer;
        private readonly Function callback;
        private IHook<Function>? hook;

        public Adapter7(IGameHook hook, IObserves7 observer)
            : base(hook)
        {
            this.observer = observer;
            callback = OnCall;
        }

        private protected override void Activate(IReloadedHooks hooks, nint address)
        {
            hook = hooks.CreateHook(callback, address);
            hook.Activate();
        }

        private nint OnCall(nint first, nint second, nint third, nint fourth, nint fifth, nint sixth, nint seventh)
        {
            try
            {
                observer.Observe(first, second, third, fourth, fifth, sixth, seventh);
            }
            catch (Exception)
            {
            }
            var result = hook!.OriginalFunction(first, second, third, fourth, fifth, sixth, seventh);
            try
            {
                observer.Returned();
            }
            catch (Exception)
            {
            }
            return result;
        }
    }

    private sealed class Adapter1WithResult : PassThrough
    {
        private delegate nint Function(nint first);

        private readonly IObserves1WithResult observer;
        private readonly Function callback;
        private IHook<Function>? hook;

        public Adapter1WithResult(IGameHook hook, IObserves1WithResult observer)
            : base(hook)
        {
            this.observer = observer;
            callback = OnCall;
        }

        private protected override void Activate(IReloadedHooks hooks, nint address)
        {
            hook = hooks.CreateHook(callback, address);
            hook.Activate();
        }

        private nint OnCall(nint first)
        {
            // The original runs first, so the observer sees what it returned; the game gets that value unchanged.
            var result = hook!.OriginalFunction(first);
            try
            {
                observer.Observe(first, result);
            }
            catch (Exception)
            {
            }
            return result;
        }
    }

    private sealed class Adapter2WithDouble : PassThrough
    {
        private delegate nint Function(nint first, double second);

        private readonly IObserves2WithDouble observer;
        private readonly Function callback;
        private IHook<Function>? hook;

        public Adapter2WithDouble(IGameHook hook, IObserves2WithDouble observer)
            : base(hook)
        {
            this.observer = observer;
            callback = OnCall;
        }

        private protected override void Activate(IReloadedHooks hooks, nint address)
        {
            hook = hooks.CreateHook(callback, address);
            hook.Activate();
        }

        private nint OnCall(nint first, double second)
        {
            try
            {
                observer.Observe(first, second);
            }
            catch (Exception)
            {
            }
            return hook!.OriginalFunction(first, second);
        }
    }

    private sealed class Adapter4WithDouble : PassThrough
    {
        private delegate nint Function(nint first, nint second, double third, nint fourth);

        private readonly IObserves4WithDouble observer;
        private readonly Function callback;
        private IHook<Function>? hook;

        public Adapter4WithDouble(IGameHook hook, IObserves4WithDouble observer)
            : base(hook)
        {
            this.observer = observer;
            callback = OnCall;
        }

        private protected override void Activate(IReloadedHooks hooks, nint address)
        {
            hook = hooks.CreateHook(callback, address);
            hook.Activate();
        }

        private nint OnCall(nint first, nint second, double third, nint fourth)
        {
            try
            {
                observer.Observe(first, second, third, fourth);
            }
            catch (Exception)
            {
            }
            return hook!.OriginalFunction(first, second, third, fourth);
        }
    }

    private sealed class Adapter5WithDouble : PassThrough
    {
        private delegate nint Function(nint first, nint second, nint third, double fourth, nint fifth);

        private readonly IObserves5WithDouble observer;
        private readonly Function callback;
        private IHook<Function>? hook;

        public Adapter5WithDouble(IGameHook hook, IObserves5WithDouble observer)
            : base(hook)
        {
            this.observer = observer;
            callback = OnCall;
        }

        private protected override void Activate(IReloadedHooks hooks, nint address)
        {
            hook = hooks.CreateHook(callback, address);
            hook.Activate();
        }

        private nint OnCall(nint first, nint second, nint third, double fourth, nint fifth)
        {
            try
            {
                observer.Observe(first, second, third, fourth, fifth);
            }
            catch (Exception)
            {
            }
            return hook!.OriginalFunction(first, second, third, fourth, fifth);
        }
    }

    private sealed class Adapter4WithResult : PassThrough
    {
        private delegate nint Function(nint first, nint second, nint third, nint fourth);

        private readonly IObserves4WithResult observer;
        private readonly Function callback;
        private IHook<Function>? hook;

        public Adapter4WithResult(IGameHook hook, IObserves4WithResult observer)
            : base(hook)
        {
            this.observer = observer;
            callback = OnCall;
        }

        private protected override void Activate(IReloadedHooks hooks, nint address)
        {
            hook = hooks.CreateHook(callback, address);
            hook.Activate();
        }

        private nint OnCall(nint first, nint second, nint third, nint fourth)
        {
            var result = hook!.OriginalFunction(first, second, third, fourth);
            try
            {
                observer.Observe(first, second, third, fourth, result);
            }
            catch (Exception)
            {
            }
            return result;
        }
    }

    private sealed class Adapter6WithResult : PassThrough
    {
        private delegate nint Function(nint first, nint second, nint third, nint fourth, nint fifth, nint sixth);

        private readonly IObserves6WithResult observer;
        private readonly Function callback;
        private IHook<Function>? hook;

        public Adapter6WithResult(IGameHook hook, IObserves6WithResult observer)
            : base(hook)
        {
            this.observer = observer;
            callback = OnCall;
        }

        private protected override void Activate(IReloadedHooks hooks, nint address)
        {
            hook = hooks.CreateHook(callback, address);
            hook.Activate();
        }

        private nint OnCall(nint first, nint second, nint third, nint fourth, nint fifth, nint sixth)
        {
            var result = hook!.OriginalFunction(first, second, third, fourth, fifth, sixth);
            try
            {
                observer.Observe(first, second, third, fourth, fifth, sixth, result);
            }
            catch (Exception)
            {
            }
            return result;
        }
    }
}

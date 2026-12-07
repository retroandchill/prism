// @file PublicationOnlyValue.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Prism.Utils;

internal static class PublicationOnlyValue
{
    public static PublicationOnlyValue<T> Create<T>(T value)
    {
        return new PublicationOnlyValue<T>(value);
    }
}

internal struct PublicationOnlyValue<T>
{
    private const byte Uninitialized = 0;
    private const byte Initializing = 1;
    private const byte Initialized = 2;

    private byte _state;
    private T _value;

    public PublicationOnlyValue(T value)
    {
        _state = Initialized;
        _value = value;
    }

    public T GetOrInitialize<TState>(TState state, Func<TState, T> factory, Action<TState>? onComplete = null)
    {
        if (Volatile.Read(ref _state) == Initialized)
            return _value;

        var computed = factory(state);

        if (Interlocked.CompareExchange(ref _state, Initializing, Uninitialized) == Uninitialized)
        {
            _value = computed;
            Volatile.Write(ref _state, Initialized);
            onComplete?.Invoke(state);
            return _value;
        }

        var spinWait = new SpinWait();
        while (Volatile.Read(ref _state) != Initialized)
            spinWait.SpinOnce();

        return _value;
    }

    public T GetOrInitialize<TState, TCollector>(
        TState state,
        Func<TState, TCollector> collectorFactory,
        Func<TState, TCollector, T> factory,
        Action<TState, TCollector>? onComplete = null
    )
        where TCollector : class
    {
        if (Volatile.Read(ref _state) == Initialized)
            return _value;

        var collector = collectorFactory(state);
        try
        {
            var computed = factory(state, collector);

            if (Interlocked.CompareExchange(ref _state, Initializing, Uninitialized) == Uninitialized)
            {
                _value = computed;
                Volatile.Write(ref _state, Initialized);
                onComplete?.Invoke(state, collector);
                return _value;
            }

            var spinWait = new SpinWait();
            while (Volatile.Read(ref _state) != Initialized)
                spinWait.SpinOnce();

            return _value;
        }
        finally
        {
            if (collector is IDisposable disposable)
                disposable.Dispose();
        }
    }
}

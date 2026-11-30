// @file ReadWriteLockingExtensions.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Prism.Utils;

public readonly ref struct ReadLockScope(ReaderWriterLockSlim lockSlim) : IDisposable
{
    public void Dispose()
    {
        lockSlim.ExitReadLock();
    }
}

public readonly ref struct UpgradableReadLockScope(ReaderWriterLockSlim lockSlim) : IDisposable
{
    public void Dispose()
    {
        lockSlim.ExitUpgradeableReadLock();
    }
}

public readonly ref struct WriteLockScope(ReaderWriterLockSlim lockSlim) : IDisposable
{
    public void Dispose()
    {
        lockSlim.ExitWriteLock();
    }
}

public static class ReadWriteLockingExtensions
{
    extension(ReaderWriterLockSlim lockSlim)
    {
        public ReadLockScope EnterReadScope()
        {
            lockSlim.EnterReadLock();
            return new ReadLockScope(lockSlim);
        }

        public UpgradableReadLockScope EnterUpgradeableReadScope()
        {
            lockSlim.EnterUpgradeableReadLock();
            return new UpgradableReadLockScope(lockSlim);
        }

        public WriteLockScope EnterWriteScope()
        {
            lockSlim.EnterWriteLock();
            return new WriteLockScope(lockSlim);
        }
    }

    extension(ImmutableInterlocked)
    {
        public static ImmutableArray<T> VolatileRead<T>(ref readonly ImmutableArray<T> location)
        {
            var value = location;
            Volatile.ReadBarrier();
            return value;
        }
    }
}

using System.Runtime.CompilerServices;

namespace Prism.Utils;

public static class VolatileExtensions
{
    extension(Volatile)
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T Read<T>(ref T value)
            where T : unmanaged, Enum
        {
            return Unsafe.SizeOf<T>() switch
            {
                1 => Unsafe.BitCast<byte, T>(Volatile.Read(ref Unsafe.As<T, byte>(ref value))),
                2 => Unsafe.BitCast<short, T>(Volatile.Read(ref Unsafe.As<T, short>(ref value))),
                4 => Unsafe.BitCast<int, T>(Volatile.Read(ref Unsafe.As<T, int>(ref value))),
                8 => Unsafe.BitCast<long, T>(Volatile.Read(ref Unsafe.As<T, long>(ref value))),
                _ => throw new NotSupportedException(),
            };
        }
    }
}

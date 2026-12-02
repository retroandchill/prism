#include <cstdint>

extern "C" {
    std::int32_t ret_i32(int32_t a)
    {
        return a;
    }

    std::int64_t ret_i64(int64_t a)
    {
        return a;
    }

    float ret_f32(float a)
    {
        return a;
    }

    double ret_f64(double a)
    {
        return a;
    }

    void* ret_ptr(void* p)
    {
        return p;
    }

    double mix1(std::int32_t a, double b, int32_t c, float d)
    {
        return a + b + c + d;
    }

    struct S8 { std::uint64_t a; } ;
    struct S9 { std::uint64_t a; std::uint8_t b; };

    S8 ret_s8(S8 x)
    {
        return x;
    }

    S9 ret_s9(S9 x)
    {
        return x;
    }

    std::uint64_t take_s8(S8 x)
    {
        return x.a;
    }

    std::uint64_t take_s9(S9 x)
    {
        return x.a;
    }
}

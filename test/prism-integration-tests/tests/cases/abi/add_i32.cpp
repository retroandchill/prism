#include <cstdint>

extern "C" std::int32_t add_i32(std::int32_t a, std::int32_t b);

int main()
{
    return add_i32(20, 22) == 42 ? 0 : 1;
}

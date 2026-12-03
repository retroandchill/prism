#include <cstdint>

extern "C" std::uint32_t add_u32(std::uint32_t a, std::uint32_t b);

int main()
{
    return add_u32(20, 22) == 42 ? 0 : 1;
}

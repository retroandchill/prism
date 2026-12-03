#include <cstdint>

extern "C" std::uint16_t add_u16(std::uint16_t a, std::uint16_t b);

int main()
{
    return add_u16(20, 22) == 42 ? 0 : 1;
}

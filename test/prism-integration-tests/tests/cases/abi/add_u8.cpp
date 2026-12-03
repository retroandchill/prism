#include <cstdint>

extern "C" std::uint8_t add_u8(std::uint8_t a, std::uint8_t b);

int main()
{
    return add_u8(20, 22) == 42 ? 0 : 1;
}

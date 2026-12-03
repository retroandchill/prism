#include <cstdint>

extern "C" std::int16_t add_i16(std::int16_t a, std::int16_t b);

int main()
{
    return add_i16(20, 22) == 42 ? 0 : 1;
}

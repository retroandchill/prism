#include <cstdint>

extern "C" std::int8_t add_i8(std::int8_t a, std::int8_t b);

int main()
{
    return add_i8(20, 22) == 42 ? 0 : 1;
}

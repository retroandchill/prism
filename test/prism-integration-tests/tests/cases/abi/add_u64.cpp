#include <cstdint>

extern "C" std::uint64_t add_u64(std::uint64_t a, std::uint64_t b);

int main()
{
    return add_u64(20, 22) == 42 ? 0 : 1;
}

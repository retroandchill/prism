#include <cstdint>

extern "C" std::int64_t add_i64(std::int64_t a, std::int64_t b);

int main()
{
    return add_i64(20, 22) == 42 ? 0 : 1;
}

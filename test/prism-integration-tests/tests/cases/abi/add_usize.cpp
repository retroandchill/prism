#include <cstddef>

extern "C" std::size_t add_usize(std::size_t a, std::size_t b);

int main()
{
    return add_usize(20, 22) == 42 ? 0 : 1;
}

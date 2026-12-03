#include <cstddef>

extern "C" std::ptrdiff_t add_isize(std::ptrdiff_t a, std::ptrdiff_t b);

int main()
{
    return add_isize(20, 22) == 42 ? 0 : 1;
}

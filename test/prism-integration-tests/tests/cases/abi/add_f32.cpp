extern "C" float add_f32(float a, float b);

int main()
{
    return add_f32(20, 22) == 42 ? 0 : 1;
}

extern "C" double add_f64(double a, double b);

int main()
{
    return add_f64(20, 22) == 42 ? 0 : 1;
}

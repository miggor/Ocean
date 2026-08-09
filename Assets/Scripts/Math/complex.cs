public struct complex
{
    public float a, b;
    static public uint additions = 0;
    static public uint multiplications = 0;

    public complex(float a, float b)
    {
        this.a = a;
        this.b = b;
    }
    public complex conj()
    {
        return new complex(this.a, -this.b);
    }
    public static complex operator *(complex left, complex right)
    {
        complex.multiplications++;
        return new complex(left.a * right.a - left.b * right.b, left.a * right.b + left.b * right.a);
    }
    public static complex operator +(complex left, complex right)
    {
        complex.additions++;
        return new complex(left.a + right.a, left.b + right.b);
    }
    public static complex operator -(complex left, complex right)
    {
        complex.additions++;
        return new complex(left.a - right.a, left.b - right.b);
    }
    public static complex operator -(complex left)
    {
        return new complex(-left.a, -left.b);
    }
    public static complex operator *(complex left, float c)
    {
        return new complex(left.a * c, left.b * c);
    }

    public static void reset()
    {
        complex.additions = 0;
        complex.multiplications = 0;
    }
};


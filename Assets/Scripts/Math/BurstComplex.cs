using Unity.Burst;

[BurstCompile]
public struct BurstComplex
{
    public float a, b;
    
    // 静态常量
    public static BurstComplex i => new BurstComplex(0, 1);

    public BurstComplex(float a, float b)
    {
        this.a = a;
        this.b = b;
    }

    public BurstComplex conj()
    {
        return new BurstComplex(this.a, -this.b);
    }

    public static BurstComplex operator *(BurstComplex left, BurstComplex right)
    {
        return new BurstComplex(
            left.a * right.a - left.b * right.b, 
            left.a * right.b + left.b * right.a
        );
    }

    public static BurstComplex operator +(BurstComplex left, BurstComplex right)
    {
        return new BurstComplex(left.a + right.a, left.b + right.b);
    }

    public static BurstComplex operator -(BurstComplex left, BurstComplex right)
    {
        return new BurstComplex(left.a - right.a, left.b - right.b);
    }

    public static BurstComplex operator -(BurstComplex left)
    {
        return new BurstComplex(-left.a, -left.b);
    }

    public static BurstComplex operator *(BurstComplex left, float c)
    {
        return new BurstComplex(left.a * c, left.b * c);
    }

    // 隐式转换操作符，方便与普通complex互转
    public static implicit operator complex(BurstComplex bc)
    {
        return new complex(bc.a, bc.b);
    }

    public static implicit operator BurstComplex(complex c)
    {
        return new BurstComplex(c.a, c.b);
    }
} 
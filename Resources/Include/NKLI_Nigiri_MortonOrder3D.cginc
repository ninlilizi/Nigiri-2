// Morten Order codec functions.
// Derived from https://github.com/Forceflow/libmorton/
// Licence: MIT

/// <summary>
/// Morton 3D Magic-bits Encode
/// Usage: uint = morton3D_Magicbits_Encode(uint X, uint Y, uint Z)
/// </summary>
inline uint morton3D_SplitBy3bits(uint a)
{
	uint x = (a) & 0x000003ff;
	x = (x | x << 16) & 0x30000ff;
	x = (x | x << 8)  & 0x0300f00f;
	x = (x | x << 4)  & 0x30c30c3;
	x = (x | x << 2)  & 0x9249249;
	return x;
}
inline uint morton3D_Magicbits_Encode(uint x, uint y, uint z) {
	return morton3D_SplitBy3bits(x) | (morton3D_SplitBy3bits(y) << 1) | (morton3D_SplitBy3bits(z) << 2);
}

/// <summary>
/// Morton 3D Magic-bits Decode
/// Usage: uint3 = morton3D_Magicbits_Decode(uint MortonIndex)
/// </summary>
inline uint morton3D_GetThirdBits(uint m)
{
	uint x = m & 0x9249249;
	x = (x ^ (x >> 2)) & 0x30c30c3;
	x = (x ^ (x >> 4)) & 0x0300f00f;
	x = (x ^ (x >> 8)) & 0x30000ff;
	x = (x ^ (x >> 16)) & 0x000003ff;
	return x;
}
inline uint3 morton3D_Magicbits_Decode(uint morton)
{
	return uint3(morton3D_GetThirdBits(morton), morton3D_GetThirdBits(morton >> 1), morton3D_GetThirdBits(morton >> 2));
}


/// <summary>
// Expands a 10-bit integer into 30 bits
// by inserting 2 zeros after each bit.
/// </summary>
unsigned int expandBits(unsigned int v)
{
    v = (v * 0x00010001u) & 0xFF0000FFu;
    v = (v * 0x00000101u) & 0x0F00F00Fu;
    v = (v * 0x00000011u) & 0xC30C30C3u;
    v = (v * 0x00000005u) & 0x49249249u;
    return v;
}

// Calculates a 30-bit Morton code for the
// given 3D point located within the unit cube [0,1].
unsigned int morton3D(float x, float y, float z)
{
    x = min(max(x * 1024.0f, 0.0f), 1023.0f);
    y = min(max(y * 1024.0f, 0.0f), 1023.0f);
    z = min(max(z * 1024.0f, 0.0f), 1023.0f);
    unsigned int xx = expandBits((unsigned int) x);
    unsigned int yy = expandBits((unsigned int) y);
    unsigned int zz = expandBits((unsigned int) z);
    return xx * 4 + yy * 2 + zz;
}

// pack 3 10-bit indices into a 30-bit Morton code
// Credits: http://and-what-happened.blogspot.com/2011/08/fast-2d-and-3d-hilbert-curves-and.html
inline uint Morton_3D_Encode_10bit(uint index1, uint index2, uint index3)
{
    index1 &= 0x000003ff;
    index2 &= 0x000003ff;
    index3 &= 0x000003ff;
    index1 |= (index1 << 16);
    index2 |= (index2 << 16);
    index3 |= (index3 << 16);
    index1 &= 0x030000ff;
    index2 &= 0x030000ff;
    index3 &= 0x030000ff;
    index1 |= (index1 << 8);
    index2 |= (index2 << 8);
    index3 |= (index3 << 8);
    index1 &= 0x0300f00f;
    index2 &= 0x0300f00f;
    index3 &= 0x0300f00f;
    index1 |= (index1 << 4);
    index2 |= (index2 << 4);
    index3 |= (index3 << 4);
    index1 &= 0x030c30c3;
    index2 &= 0x030c30c3;
    index3 &= 0x030c30c3;
    index1 |= (index1 << 2);
    index2 |= (index2 << 2);
    index3 |= (index3 << 2);
    index1 &= 0x09249249;
    index2 &= 0x09249249;
    index3 &= 0x09249249;
    return (index1 | (index2 << 1) | (index3 << 2));
}

// unpack 3 10-bit indices from a 30-bit Morton code
// Credits: http://and-what-happened.blogspot.com/2011/08/fast-2d-and-3d-hilbert-curves-and.html
inline uint3 Morton_3D_Decode_10bit(const uint morton)
{

    uint3 output;
    uint value1 = morton;
    uint value2 = (value1 >> 1);
    uint value3 = (value1 >> 2);
    value1 &= 0x09249249;
    value2 &= 0x09249249;
    value3 &= 0x09249249;
    value1 |= (value1 >> 2);
    value2 |= (value2 >> 2);
    value3 |= (value3 >> 2);
    value1 &= 0x030c30c3;
    value2 &= 0x030c30c3;
    value3 &= 0x030c30c3;
    value1 |= (value1 >> 4);
    value2 |= (value2 >> 4);
    value3 |= (value3 >> 4);
    value1 &= 0x0300f00f;
    value2 &= 0x0300f00f;
    value3 &= 0x0300f00f;
    value1 |= (value1 >> 8);
    value2 |= (value2 >> 8);
    value3 |= (value3 >> 8);
    value1 &= 0x030000ff;
    value2 &= 0x030000ff;
    value3 &= 0x030000ff;
    value1 |= (value1 >> 16);
    value2 |= (value2 >> 16);
    value3 |= (value3 >> 16);
    value1 &= 0x000003ff;
    value2 &= 0x000003ff;
    value3 &= 0x000003ff;
    output.x = value1;
    output.y = value2;
    output.z = value3;
    return output;
}
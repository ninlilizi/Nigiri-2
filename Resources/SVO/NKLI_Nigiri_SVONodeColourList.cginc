/// <summary>
/// NKLI     : Nigiri - SVONodeColourList CGINC 
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

///

/// <summary>
/// List of worldspace coordinates and colours of voxels
/// Length (20B / 160b)
/// </summary>
struct SVONodeColourList
{        
	float3 position;
	float2 uv;
	float3 normal;
};


struct SVONodeColourListRelatime
{
	float3 position;
	float2 uv;
	float3 normal;
	bool fill;
};
